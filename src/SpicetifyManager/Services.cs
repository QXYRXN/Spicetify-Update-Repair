using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SpicetifyManager;

public class AppConfig
{
    public string LastNotifiedVersion { get; set; } = "";
    public string LastCheckUtc { get; set; } = "";
    public bool AutoStart { get; set; } = true;
    public int CheckIntervalHours { get; set; } = 6;
    public bool SetupCompleted { get; set; } = false;
}

public static class ConfigStore
{
    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(Logger.ConfigPath))
            {
                AppConfig c = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(Logger.ConfigPath));
                if (c != null)
                {
                    if (c.CheckIntervalHours < 1 || c.CheckIntervalHours > 168) c.CheckIntervalHours = 6;
                    return c;
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Log("Could not read config.json: " + ex.Message);
        }
        return new AppConfig();
    }

    public static void Save(AppConfig config)
    {
        try
        {
            Directory.CreateDirectory(Logger.DataDir);
            string tmp = Logger.ConfigPath + ".tmp";
            File.WriteAllText(tmp,
                JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }),
                new UTF8Encoding(false));
            File.Move(tmp, Logger.ConfigPath, true);
        }
        catch (Exception ex)
        {
            Logger.Log("Could not save config.json: " + ex.Message);
        }
    }
}

public static class Logger
{
    /// <summary>Settings, log and error reports (kept by default when uninstalling).</summary>
    public static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpicetifyManager");
    /// <summary>Folder in which the app is installed.</summary>
    public static readonly string InstallDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    public static readonly string LogPath = Path.Combine(DataDir, "app.log");
    public static readonly string ErrorDir = Path.Combine(DataDir, "ErrorReports");
    public static readonly string ConfigPath = Path.Combine(DataDir, "config.json");

    private static readonly object Gate = new();
    private static readonly List<string> Recent = new();

    public static void Log(string message)
    {
        string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}";
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(DataDir);
                File.AppendAllText(LogPath, line + Environment.NewLine, new UTF8Encoding(false));
                Recent.Add(line);
                if (Recent.Count > 300) Recent.RemoveAt(0);
            }
        }
        catch { }
    }

    public static string[] GetRecent(int count = 100)
    {
        lock (Gate) return Recent.Skip(Math.Max(0, Recent.Count - count)).ToArray();
    }

    public static string CleanOutput(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        text = Regex.Replace(text, "\x1b\\[[0-9;]*[A-Za-z]", "");
        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        // Collapse spinner frames (e.g. "- Overwriting themed assets", "\ Overwriting ...")
        // so the log and error reports stay readable.
        var lines = new List<string>();
        string lastSpinner = null;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd();
            if (line.Trim().Length == 0) continue;
            Match m = Regex.Match(line, @"^[-\\|/] (.*)$");
            if (m.Success)
            {
                string msg = m.Groups[1].Value.Trim();
                if (msg == lastSpinner) continue;
                lastSpinner = msg;
                lines.Add("... " + msg);
            }
            else
            {
                lastSpinner = null;
                lines.Add(line.Trim());
            }
        }
        return string.Join(Environment.NewLine, lines).Trim();
    }
}

public static class Paths
{
    public static string SpicetifyDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "spicetify");
    public static string SpicetifyExe => Path.Combine(SpicetifyDir, "spicetify.exe");
    public static string SpicetifyConfigDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "spicetify");
    public static string SpicetifyIni => Path.Combine(SpicetifyConfigDir, "config-xpui.ini");
    public static string SpicetifyExeFallback
    {
        get
        {
            if (File.Exists(SpicetifyExe)) return SpicetifyExe;
            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in pathEnv.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    string candidate = Path.Combine(dir.Trim().Trim('"'), "spicetify.exe");
                    if (File.Exists(candidate)) return candidate;
                }
                catch { }
            }
            return SpicetifyExe;
        }
    }

    public static string SpotifyDir
    {
        get
        {
            try
            {
                if (File.Exists(SpicetifyIni))
                {
                    foreach (string line in File.ReadLines(SpicetifyIni))
                    {
                        Match m = Regex.Match(line, @"^\s*spotify_path\s*=\s*(.+?)\s*$");
                        if (m.Success)
                        {
                            string dir = m.Groups[1].Value.Trim();
                            if (File.Exists(Path.Combine(dir, "Spotify.exe"))) return dir;
                        }
                    }
                }
            }
            catch { }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Spotify");
        }
    }

    public static string SpotifyExe => Path.Combine(SpotifyDir, "Spotify.exe");
    public static string AppsDir => Path.Combine(SpotifyDir, "Apps");
    public static string IndexHtml => Path.Combine(AppsDir, "xpui", "index.html");

    /// <summary>Microsoft Store version of Spotify (not supported by Spicetify).</summary>
    public static string StoreSpotifyExe => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Microsoft", "WindowsApps", "Spotify.exe");

    public static bool IsStoreSpotifyInstalled()
    {
        try { return File.Exists(StoreSpotifyExe); }
        catch { return false; }
    }
}

public class PatchInfo
{
    public bool SpotifyFound { get; set; }
    public bool Wrapper { get; set; }
    public string BundleVersion { get; set; } = "";
    public string SpotifyVersion { get; set; } = "";
    public int SpaCount { get; set; }
    public bool NeedsRepair { get; set; }
    public string Reason { get; set; } = "";
}

public class CommandException : Exception
{
    public string Output { get; }
    public CommandException(string message, string output) : base(message) { Output = output ?? ""; }
}

public static class Versions
{
    public static string Normalize(string v)
    {
        if (string.IsNullOrWhiteSpace(v)) return "";
        v = v.Trim().TrimStart('v', 'V');
        Match m = Regex.Match(v, @"\d+(\.\d+){1,3}");
        return m.Success ? m.Value : v;
    }

    public static int Compare(string a, string b)
    {
        string[] pa = Normalize(a).Split('.');
        string[] pb = Normalize(b).Split('.');
        int n = Math.Max(pa.Length, pb.Length);
        for (int i = 0; i < n; i++)
        {
            int x = 0, y = 0;
            if (i < pa.Length) int.TryParse(pa[i], out x);
            if (i < pb.Length) int.TryParse(pb[i], out y);
            if (x != y) return x.CompareTo(y);
        }
        return 0;
    }
}

public class LatestRelease
{
    public string Version { get; set; } = "";
    public string Url { get; set; } = "";
    /// <summary>Asset file name → SHA-256 hex digest published by GitHub (empty if none was published).</summary>
    public Dictionary<string, string> AssetDigests { get; } = new(StringComparer.OrdinalIgnoreCase);
}

public static class SpicetifyService
{
    private static readonly HttpClient Http = CreateHttp();

    private static HttpClient CreateHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("SpicetifyManager/1.0 (+Windows)");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    private static HttpClient CreateDownloadHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("SpicetifyManager/1.0 (+Windows)");
        return c;
    }

    /// <summary>
    /// Downloads the official Spicetify CLI from GitHub and extracts it to %LOCALAPPDATA%\spicetify.
    /// Existing custom apps, extensions and themes are not overwritten.
    /// </summary>
    public static string InstallSpicetify(Action<string> log)
    {
        log("Fetching latest Spicetify version ...");
        LatestRelease latest = GetLatestRelease();
        string ver = latest.Version;
        string arch = RuntimeInformation.OSArchitecture switch
        {
            Architecture.Arm64 => "arm64",
            Architecture.X86 => "x32",
            _ => "x64"
        };
        string assetName = $"spicetify-{ver}-windows-{arch}.zip";
        string url = $"https://github.com/spicetify/cli/releases/download/v{ver}/{assetName}";

        // GitHub publishes a SHA-256 digest for every release asset. Require and verify it
        // before anything is extracted or executed; never fall back to an unverified download.
        if (!latest.AssetDigests.TryGetValue(assetName, out string expectedSha256) ||
            string.IsNullOrEmpty(expectedSha256))
            throw new Exception($"Release v{ver} does not provide a valid SHA-256 digest for {assetName}.");

        string zipPath = Path.Combine(Path.GetTempPath(), $"spicetify-{ver}-{Guid.NewGuid():N}.zip");

        log($"Downloading Spicetify v{ver} ({assetName}) ...");
        try
        {
            using (var http = CreateDownloadHttp())
            using (var resp = http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
            {
                if (!resp.IsSuccessStatusCode)
                    throw new Exception($"Download failed: HTTP {(int)resp.StatusCode} {resp.ReasonPhrase} ({url})");
                using Stream src = resp.Content.ReadAsStreamAsync().GetAwaiter().GetResult();
                using var dst = File.Create(zipPath);
                src.CopyTo(dst);
            }

            string actualSha256 = GetFileSha256(zipPath);
            if (!string.Equals(actualSha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(
                    $"Integrity check failed for {assetName}: expected SHA-256 {expectedSha256}, got {actualSha256}.");
            log("Download verified (SHA-256).");

            log("Extracting Spicetify ...");
            Directory.CreateDirectory(Paths.SpicetifyDir);
            ExtractSpicetifyZip(zipPath, Paths.SpicetifyDir);
        }
        finally
        {
            try { if (File.Exists(zipPath)) File.Delete(zipPath); } catch { }
        }

        if (!File.Exists(Paths.SpicetifyExe))
            throw new Exception("Spicetify was extracted, but spicetify.exe is missing: " + Paths.SpicetifyExe);
        AddToUserPath(Paths.SpicetifyDir);
        log($"Spicetify v{ver} installed.");
        return ver;
    }

    private static void ExtractSpicetifyZip(string zipPath, string destDir)
    {
        string fullDest = Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        using ZipArchive zip = ZipFile.OpenRead(zipPath);
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;
            string rel = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
            string target = Path.GetFullPath(Path.Combine(destDir, rel));
            if (!target.StartsWith(fullDest, StringComparison.OrdinalIgnoreCase)) continue;
            string dir = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            // Do not overwrite existing custom apps, extensions and themes.
            bool userContent = rel.StartsWith("CustomApps" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                               rel.StartsWith("Extensions" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                               rel.StartsWith("Themes" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            if (userContent && File.Exists(target)) continue;
            entry.ExtractToFile(target, true);
        }
    }

    private static void AddToUserPath(string dir)
    {
        try
        {
            string path = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? "";
            string[] parts = path.Split(';', StringSplitOptions.RemoveEmptyEntries);
            bool exists = parts.Any(p => string.Equals(p.Trim().TrimEnd('\\').Trim('"'), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));
            if (!exists)
            {
                string newPath = string.IsNullOrWhiteSpace(path) ? dir : path.TrimEnd(';') + ";" + dir;
                Environment.SetEnvironmentVariable("PATH", newPath, EnvironmentVariableTarget.User);
            }
        }
        catch (Exception ex)
        {
            Logger.Log("Could not extend PATH: " + ex.Message);
        }
    }

    private static (int ExitCode, string Output) RunProcess(string exe, string args, int timeoutMs)
    {
        var psi = new ProcessStartInfo
        {
            FileName = exe,
            Arguments = args,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Path.GetDirectoryName(exe) ?? Environment.CurrentDirectory
        };
        using var p = new Process { StartInfo = psi };
        p.Start();
        try { p.StandardInput.Close(); } catch { }
        Task<string> outTask = p.StandardOutput.ReadToEndAsync();
        Task<string> errTask = p.StandardError.ReadToEndAsync();
        bool exited = p.WaitForExit(timeoutMs);
        if (!exited)
        {
            try { p.Kill(true); } catch { }
            throw new CommandException($"Timeout after {timeoutMs / 1000}s: {Path.GetFileName(exe)} {args}", "");
        }
        string stdout = "", stderr = "";
        try { stdout = outTask.GetAwaiter().GetResult(); } catch { }
        try { stderr = errTask.GetAwaiter().GetResult(); } catch { }
        string combined = (stdout + Environment.NewLine + stderr).Trim();
        return (p.ExitCode, combined);
    }

    public static string GetInstalledVersion()
    {
        try
        {
            string exe = Paths.SpicetifyExeFallback;
            if (!File.Exists(exe)) return "";
            var r = RunProcess(exe, "--version", 20000);
            string clean = Logger.CleanOutput(r.Output);
            Match m = Regex.Match(clean, @"(\d+\.\d+\.\d+)");
            return m.Success ? m.Groups[1].Value : "";
        }
        catch (Exception ex)
        {
            Logger.Log("Could not read version: " + ex.Message);
            return "";
        }
    }

    private static string GetFileSha256(string path)
    {
        using FileStream fs = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(fs)).ToLowerInvariant();
    }

    private static string NormalizeDigest(string digest)
    {
        if (string.IsNullOrWhiteSpace(digest)) return "";
        digest = digest.Trim();
        if (!digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) return "";
        string hex = digest.Substring(7).Trim();
        if (hex.Length != 64) return "";
        foreach (char c in hex)
            if (!Uri.IsHexDigit(c)) return "";
        return hex.ToLowerInvariant();
    }

    private static string GetJsonString(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object &&
        obj.TryGetProperty(name, out JsonElement value) &&
        value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    public static LatestRelease GetLatestRelease()
    {
        using HttpResponseMessage resp = Http.GetAsync("https://api.github.com/repos/spicetify/cli/releases/latest").GetAwaiter().GetResult();
        if (!resp.IsSuccessStatusCode)
            throw new Exception($"GitHub returned {(int)resp.StatusCode} {resp.ReasonPhrase}");
        string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        string tag = GetJsonString(root, "tag_name");
        string url = GetJsonString(root, "html_url");
        string ver = Versions.Normalize(tag);
        if (string.IsNullOrEmpty(ver)) throw new Exception("GitHub response did not contain a version.");
        var release = new LatestRelease { Version = ver, Url = url };
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("assets", out JsonElement assets) &&
            assets.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement asset in assets.EnumerateArray())
            {
                string name = GetJsonString(asset, "name");
                if (string.IsNullOrEmpty(name)) continue;
                release.AssetDigests[name] = NormalizeDigest(GetJsonString(asset, "digest"));
            }
        }
        return release;
    }

    public static PatchInfo GetPatchInfo(string installedVersion = null)
    {
        var info = new PatchInfo();
        if (string.IsNullOrEmpty(installedVersion)) installedVersion = GetInstalledVersion();
        info.SpotifyFound = File.Exists(Paths.SpotifyExe);
        if (!info.SpotifyFound)
        {
            info.Reason = "Spotify was not found";
            return info;
        }
        try
        {
            info.SpotifyVersion = FileVersionInfo.GetVersionInfo(Paths.SpotifyExe).ProductVersion ?? "";
            if (!string.IsNullOrEmpty(info.SpotifyVersion)) info.SpotifyVersion = info.SpotifyVersion.Split(' ')[0].Trim();
        }
        catch { }

        try
        {
            if (Directory.Exists(Paths.AppsDir))
                info.SpaCount = Directory.GetFiles(Paths.AppsDir, "*.spa").Length;
        }
        catch { }

        try
        {
            if (File.Exists(Paths.IndexHtml))
            {
                string html = File.ReadAllText(Paths.IndexHtml);
                info.Wrapper = html.Contains("spicetifyWrapper", StringComparison.Ordinal);
                Match m = Regex.Match(html, "Spicetify\\.Config\\[\"version\"\\]=\"([^\"]+)\"");
                if (m.Success) info.BundleVersion = Versions.Normalize(m.Groups[1].Value);
            }
        }
        catch (Exception ex)
        {
            Logger.Log("Could not read index.html: " + ex.Message);
        }

        if (info.SpaCount > 0)
        {
            info.NeedsRepair = true;
            info.Reason = $"Spotify update detected ({info.SpaCount} x .spa)";
        }
        else if (!info.Wrapper)
        {
            info.NeedsRepair = true;
            info.Reason = "Spicetify is not included in the Spotify patch";
        }
        else if (string.IsNullOrEmpty(info.BundleVersion))
        {
            info.NeedsRepair = true;
            info.Reason = "Could not read patch version";
        }
        else if (!string.IsNullOrEmpty(installedVersion) && Versions.Compare(info.BundleVersion, installedVersion) != 0)
        {
            info.NeedsRepair = true;
            info.Reason = $"Patch version {info.BundleVersion} does not match Spicetify {installedVersion}";
        }
        return info;
    }

    private static void CloseSpotify(Action<string> log)
    {
        Process[] procs = Process.GetProcessesByName("Spotify");
        if (procs.Length == 0) return;
        log("Spotify is running – closing it ...");
        foreach (Process p in procs)
        {
            try { p.CloseMainWindow(); } catch { }
        }
        DateTime deadline = DateTime.Now.AddSeconds(12);
        while (Process.GetProcessesByName("Spotify").Length > 0 && DateTime.Now < deadline)
            Thread.Sleep(400);
        Process[] left = Process.GetProcessesByName("Spotify");
        if (left.Length > 0)
        {
            foreach (Process p in left)
            {
                try { p.Kill(true); } catch { }
            }
            Thread.Sleep(2000);
        }
        log("Spotify closed.");
    }

    private static void StartSpotify(Action<string> log)
    {
        if (Process.GetProcessesByName("Spotify").Length > 0) return;
        if (!File.Exists(Paths.SpotifyExe)) return;
        try
        {
            Process.Start(new ProcessStartInfo(Paths.SpotifyExe) { UseShellExecute = true });
            log("Spotify started.");
        }
        catch (Exception ex)
        {
            log("Could not start Spotify: " + ex.Message);
        }
    }

    /// <summary>Repairs the Spicetify patch after a Spotify update. Throws CommandException on errors.</summary>
    public static PatchInfo Repair(string installedVersion, Action<string> log, bool preferBackup = false)
    {
        if (string.IsNullOrEmpty(installedVersion)) installedVersion = GetInstalledVersion();
        if (string.IsNullOrEmpty(installedVersion)) throw new CommandException("Spicetify was not found.", "");
        if (!File.Exists(Paths.SpotifyExe)) throw new CommandException("Spotify was not found: " + Paths.SpotifyExe, "");

        string exe = Paths.SpicetifyExeFallback;
        if (!File.Exists(exe)) throw new CommandException("Spicetify was not found: " + exe, "");
        CloseSpotify(log);

        int spaCount = 0;
        try { if (Directory.Exists(Paths.AppsDir)) spaCount = Directory.GetFiles(Paths.AppsDir, "*.spa").Length; } catch { }

        string args = (spaCount > 0 || preferBackup) ? "backup apply" : "apply";
        log(spaCount > 0
            ? $"Spotify update detected ({spaCount} x .spa) -> backup + apply"
            : preferBackup ? "First-time setup -> backup + apply" : "Applying patch (apply) ...");
        var r = RunProcess(exe, args, 300000);
        string clean = Logger.CleanOutput(r.Output);
        Logger.Log("spicetify " + args + " -> ExitCode " + r.ExitCode + Environment.NewLine + Truncate(clean, 4000));

        PatchInfo info = GetPatchInfo(installedVersion);
        bool ok = IsPatchOk(info, installedVersion);
        bool shouldRetry = clean.Contains("outdated", StringComparison.OrdinalIgnoreCase) ||
                           (r.ExitCode != 0 && clean.Contains("restore", StringComparison.OrdinalIgnoreCase));
        if (!ok && shouldRetry)
        {
            // Typical cases: outdated preprocessed data ("outdated") or an existing backup that
            // cannot be overwritten ("restore first then backup").
            log("Rebuilding patch from backup -> restore + backup + apply");
            r = RunProcess(exe, "restore backup apply", 300000);
            clean = Logger.CleanOutput(r.Output);
            Logger.Log("spicetify restore backup apply -> ExitCode " + r.ExitCode + Environment.NewLine + Truncate(clean, 4000));
            info = GetPatchInfo(installedVersion);
            ok = IsPatchOk(info, installedVersion);
        }
        if (!ok)
        {
            string reason = $"Patch verification failed (Wrapper={info.Wrapper}, Bundle={info.BundleVersion}, Spicetify={installedVersion}, .spa={info.SpaCount})";
            throw new CommandException(reason, clean);
        }

        log("OK: Spicetify " + installedVersion + " is active.");
        StartSpotify(log);
        return info;
    }

    private static bool IsPatchOk(PatchInfo info, string installedVersion) =>
        info.SpotifyFound && info.SpaCount == 0 && info.Wrapper &&
        !string.IsNullOrEmpty(info.BundleVersion) && Versions.Compare(info.BundleVersion, installedVersion) == 0;

    /// <summary>Runs "spicetify upgrade". Throws CommandException on errors.</summary>
    public static (string NewVersion, string Output) Upgrade(string oldVersion, Action<string> log)
    {
        string exe = Paths.SpicetifyExeFallback;
        if (!File.Exists(exe)) throw new CommandException("Spicetify was not found: " + exe, "");
        log("Running spicetify upgrade ...");
        // Spicetify's own "upgrade" command also re-patches Spotify and restarts it, so allow
        // it the same time budget as a repair.
        var r = RunProcess(exe, "upgrade", 300000);
        string clean = Logger.CleanOutput(r.Output);
        Logger.Log("spicetify upgrade -> ExitCode " + r.ExitCode + Environment.NewLine + Truncate(clean, 4000));
        Thread.Sleep(1500);
        string newVersion = GetInstalledVersion();
        bool failed = r.ExitCode != 0 && string.IsNullOrEmpty(newVersion);
        if (failed) throw new CommandException("spicetify upgrade failed (ExitCode " + r.ExitCode + ").", clean);
        return (newVersion, clean);
    }

    public static string Truncate(string s, int max)
    {
        if (string.IsNullOrEmpty(s) || s.Length <= max) return s ?? "";
        return "..." + s.Substring(s.Length - max);
    }
}

public static class ErrorReporter
{
    public static string Write(string operation, Exception ex, string commandOutput = "")
    {
        string path = "";
        try
        {
            Directory.CreateDirectory(Logger.ErrorDir);
            string fileName = $"Error_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.txt";
            path = Path.Combine(Logger.ErrorDir, fileName);
            var sb = new StringBuilder();
            sb.AppendLine("============================================================");
            sb.AppendLine(" Spicetify Update & Repair - Error report");
            sb.AppendLine("============================================================");
            sb.AppendLine("Time      : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Operation : " + operation);
            sb.AppendLine("App       : " + (System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "?"));
            sb.AppendLine();
            sb.AppendLine("--- ERROR ---");
            sb.AppendLine(ex?.ToString() ?? "(no error message)");
            if (ex?.InnerException != null)
            {
                sb.AppendLine();
                sb.AppendLine("--- INNER EXCEPTION ---");
                sb.AppendLine(ex.InnerException.ToString());
            }
            sb.AppendLine();
            if (!string.IsNullOrWhiteSpace(commandOutput))
            {
                sb.AppendLine("--- COMMAND OUTPUT ---");
                sb.AppendLine(commandOutput);
                sb.AppendLine();
            }

            sb.AppendLine("--- SYSTEM ---");
            sb.AppendLine("Windows   : " + Environment.OSVersion.VersionString);
            sb.AppendLine("64-bit    : " + Environment.Is64BitOperatingSystem);
            sb.AppendLine("User      : " + Environment.UserName);
            sb.AppendLine("PC        : " + Environment.MachineName);
            sb.AppendLine();
            sb.AppendLine("--- PATHS & VERSIONS ---");
            sb.AppendLine("Data folder     : " + Logger.DataDir);
            sb.AppendLine("Program folder  : " + Logger.InstallDir);
            sb.AppendLine("spicetify.exe   : " + Paths.SpicetifyExeFallback + (File.Exists(Paths.SpicetifyExeFallback) ? "" : " (NOT FOUND)"));
            sb.AppendLine("Config (ini)    : " + Paths.SpicetifyIni + (File.Exists(Paths.SpicetifyIni) ? "" : " (NOT FOUND)"));
            sb.AppendLine("Spotify folder  : " + Paths.SpotifyDir);
            sb.AppendLine("Spotify.exe     : " + Paths.SpotifyExe + (File.Exists(Paths.SpotifyExe) ? "" : " (NOT FOUND)"));
            sb.AppendLine("Apps folder     : " + Paths.AppsDir);
            try { sb.AppendLine("Spicetify version (direct): " + SpicetifyService.GetInstalledVersion()); } catch { }
            try
            {
                PatchInfo pi = SpicetifyService.GetPatchInfo();
                sb.AppendLine($"Spotify version : {pi.SpotifyVersion}");
                sb.AppendLine($"Patch           : Wrapper={pi.Wrapper}, BundleVersion={pi.BundleVersion}, .spa={pi.SpaCount}, NeedsRepair={pi.NeedsRepair}, Reason={pi.Reason}");
            }
            catch { }
            try
            {
                if (File.Exists(Logger.ConfigPath)) sb.AppendLine("config.json     : " + File.ReadAllText(Logger.ConfigPath));
            }
            catch { }
            sb.AppendLine();
            sb.AppendLine("--- LAST LOG LINES ---");
            foreach (string line in Logger.GetRecent(120)) sb.AppendLine(line);
            sb.AppendLine();
            sb.AppendLine("--- END ---");

            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            Logger.Log("Error report created: " + path);
        }
        catch (Exception writeEx)
        {
            Logger.Log("Could not write error report: " + writeEx.Message);
        }
        return path;
    }
}

public static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "SpicetifyManager";

    public static void Set(bool enabled, string exePath)
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true);
            if (key == null) return;
            if (enabled) key.SetValue(ValueName, "\"" + exePath + "\" --tray");
            else if (key.GetValue(ValueName) != null) key.DeleteValue(ValueName, false);
        }
        catch (Exception ex)
        {
            Logger.Log("Could not set autostart: " + ex.Message);
        }
    }

    public static bool IsEnabled()
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false);
            return key?.GetValue(ValueName) != null;
        }
        catch { return false; }
    }
}
