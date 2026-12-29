using System.Drawing;
using System.Windows.Forms;

namespace SpicetifyManager;

public class AppController : ApplicationContext
{
    private readonly AppConfig config;
    private readonly MainForm form;
    private readonly NotifyIcon tray;
    private readonly EventWaitHandle showEvent;
    private readonly System.Windows.Forms.Timer checkTimer;
    private readonly RegisteredWaitHandle showWait;
    private readonly string exePath;
    private readonly int uiThreadId;
    private readonly WindowsFormsSynchronizationContext uiContext;

    private UpdatePopup popup;
    private string installed = "";
    private string latest = "";
    private string lastCheck = "not checked yet";
    private PatchInfo patch;
    private string statusText = "Starting ...";
    private Color statusColor = Theme.Text;
    private bool busy;
    private bool updateAvailable;

    public bool Exiting { get; private set; }

    public AppController(bool startHidden, EventWaitHandle showEvent)
    {
        this.showEvent = showEvent;
        exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        // Capture the UI thread and its WinForms marshalling context once so that the
        // single-instance callback (which runs on a thread-pool thread) can always reach the
        // UI thread, independent of the form's current handle/visibility state.
        uiThreadId = Environment.CurrentManagedThreadId;
        uiContext = SynchronizationContext.Current as WindowsFormsSynchronizationContext
                    ?? new WindowsFormsSynchronizationContext();
        config = ConfigStore.Load();

        Logger.Log($"App started (v{Application.ProductVersion}, tray={startHidden})");

        // Keep the registry entry in sync with the stored preference (also removes a stale entry).
        AutoStart.Set(config.AutoStart, exePath);

        form = new MainForm();
        form.CheckRequested += async () => await CheckAsync(true);
        form.InstallRequested += async () => await InstallAsync();
        form.RepairRequested += async () => await RepairAsync(true);
        form.LogRequested += () => OpenFile(Logger.LogPath);
        form.ReportsRequested += () =>
        {
            try { Directory.CreateDirectory(Logger.ErrorDir); } catch { }
            OpenFolder(Logger.ErrorDir);
        };
        form.SetupRequested += () => OpenSetup();
        form.AutoStartChanged += enabled =>
        {
            config.AutoStart = enabled;
            SaveConfig();
            AutoStart.Set(enabled, exePath);
            Logger.Log("Autostart: " + (enabled ? "on" : "off"));
        };
        form.FormClosing += (s, e) =>
        {
            if (Exiting) return;
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                form.Hide();
            }
        };
        form.FormClosed += (s, e) =>
        {
            // Closed for a reason other than the title-bar X button (e.g. Task Manager or
            // Windows shutdown): finish cleanly instead of leaving an invisible tray process.
            if (Exiting) return;
            Exiting = true;
            Shutdown();
            ExitThread();
        };

        tray = new NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Spicetify Update & Repair",
            Visible = true
        };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open", null, (s, e) => ShowMain());
        menu.Items.Add("Check for updates", null, async (s, e) => await CheckAsync(true));
        menu.Items.Add("Repair Spotify", null, async (s, e) => await RepairAsync(true));
        menu.Items.Add("Set up ...", null, (s, e) => OpenSetup());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (s, e) => ExitApp());
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (s, e) => ShowMain();
        tray.BalloonTipClicked += (s, e) => ShowMain();

        checkTimer = new System.Windows.Forms.Timer();
        int hours = Math.Clamp(config.CheckIntervalHours, 1, 168);
        checkTimer.Interval = (int)Math.Min(int.MaxValue, (long)hours * 3600 * 1000);
        checkTimer.Tick += async (s, e) => await CheckAsync(false);
        checkTimer.Start();

        IntPtr handle = form.Handle;
        showWait = ThreadPool.RegisterWaitForSingleObject(showEvent, (state, timedOut) => ShowMain(), null, Timeout.Infinite, false);

        UpdateUi();

        if (!startHidden)
        {
            form.Show();
            form.Activate();
        }

        form.BeginInvoke(new Action(async () =>
        {
            await Task.Delay(700);
            await CheckAsync(false);
        }));
    }

    private Icon LoadIcon()
    {
        try { return Icon.ExtractAssociatedIcon(exePath) ?? SystemIcons.Application; }
        catch { return SystemIcons.Application; }
    }

    private void SaveConfig()
    {
        ConfigStore.Save(config);
    }

    private void ShowMain()
    {
        if (form == null || form.IsDisposed) return;
        if (Environment.CurrentManagedThreadId != uiThreadId)
        {
            try { uiContext.Post(_ => ShowMain(), null); } catch (Exception ex) { Logger.Log("ShowMain post failed: " + ex.Message); }
            return;
        }
        if (!form.Visible) form.Show();
        if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
        form.Activate();
        form.BringToFront();
    }

    private void SetStatus(string text, Color color)
    {
        statusText = text;
        statusColor = color;
        UpdateUi();
    }

    private void UpdateUi()
    {
        if (form == null || form.IsDisposed) return;
        var s = new UiState
        {
            StatusText = statusText,
            StatusColor = statusColor,
            Installed = installed,
            Latest = latest,
            LastCheck = lastCheck,
            Busy = busy,
            UpdateAvailable = updateAvailable,
            AutoStart = config.AutoStart
        };
        if (patch != null && patch.SpotifyFound)
        {
            s.Spotify = string.IsNullOrEmpty(patch.SpotifyVersion) ? "found" : "v" + patch.SpotifyVersion;
            s.Patch = patch.NeedsRepair ? "needs repair" : "active (Spicetify v" + patch.BundleVersion + ")";
        }
        else
        {
            s.Spotify = patch == null ? "" : "not found";
            s.Patch = patch == null ? "" : "–";
        }
        form.ApplyState(s);
    }

    private void NotifyUpdate()
    {
        string text = $"Version v{latest} is available (installed: v{installed}). Click here or open the app to update.";
        tray.ShowBalloonTip(10000, "New Spicetify version available", text, ToolTipIcon.Info);
        ShowUpdatePopup();
    }

    private void ShowUpdatePopup()
    {
        if (popup != null && !popup.IsDisposed)
        {
            popup.Activate();
            return;
        }
        var p = new UpdatePopup(installed, latest);
        p.InstallClicked += () => { _ = InstallAsync(); };
        popup = p;
        p.Show();
    }

    private void ReportErrorBalloon(string title, string path)
    {
        string fileName = string.IsNullOrEmpty(path) ? "?" : Path.GetFileName(path);
        Logger.Log(title + " – report: " + path);
        tray.ShowBalloonTip(10000, title, "Error report saved: " + fileName + " (Error reports folder)", ToolTipIcon.Error);
        if (form.Visible)
        {
            MessageBox.Show(form,
                title + ".\n\nAn error report has been saved:\n" + path + "\n\nPlease share this file with the developer.",
                "Spicetify Update & Repair", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenFile(string path)
    {
        try
        {
            if (System.IO.File.Exists(path)) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("notepad.exe", "\"" + path + "\"") { UseShellExecute = true });
        }
        catch (Exception ex) { Logger.Log("Could not open file: " + ex.Message); }
    }

    private void OpenFolder(string path)
    {
        try
        {
            if (Directory.Exists(path)) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
        }
        catch (Exception ex) { Logger.Log("Could not open folder: " + ex.Message); }
    }

    private async Task CheckAsync(bool manual)
    {
        if (busy) return;
        busy = true;
        SetStatus("Checking for updates ...", Theme.Blue);
        try
        {
            var res = await Task.Run(() =>
            {
                string inst = SpicetifyService.GetInstalledVersion();
                PatchInfo p = SpicetifyService.GetPatchInfo(inst);
                string lat = "";
                string err = "";
                try { lat = SpicetifyService.GetLatestRelease().Version; }
                catch (Exception ex) { err = ex.Message; }
                return (inst, p, lat, err);
            });

            installed = res.inst;
            patch = res.p;
            lastCheck = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            config.LastCheckUtc = DateTime.UtcNow.ToString("o");
            if (!string.IsNullOrEmpty(res.lat)) latest = res.lat;
            SaveConfig();

            updateAvailable = !string.IsNullOrEmpty(installed) && !string.IsNullOrEmpty(latest) &&
                              Versions.Compare(latest, installed) > 0;

            if (!string.IsNullOrEmpty(res.err)) Logger.Log("Update check failed: " + res.err);

            busy = false;
            if (patch != null && patch.SpotifyFound && patch.NeedsRepair && !string.IsNullOrEmpty(installed))
            {
                Logger.Log("Repair required: " + patch.Reason);
                bool repaired = await RepairInternalAsync(false);
                if (repaired && updateAvailable && config.LastNotifiedVersion != latest)
                {
                    config.LastNotifiedVersion = latest;
                    SaveConfig();
                    NotifyUpdate();
                }
                return;
            }

            if (string.IsNullOrEmpty(installed) && (patch == null || !patch.SpotifyFound)) SetStatus("Spotify & Spicetify not found", Theme.Red);
            else if (string.IsNullOrEmpty(installed)) SetStatus("Spicetify not found", Theme.Red);
            else if (patch != null && !patch.SpotifyFound) SetStatus("Spotify not found", Theme.Red);
            else if (!string.IsNullOrEmpty(res.err)) SetStatus("Update check failed (internet?)", Theme.Orange);
            else if (updateAvailable) SetStatus("Update available", Theme.Orange);
            else SetStatus("All up to date", Theme.Green);

            UpdateUi();

            if (updateAvailable && config.LastNotifiedVersion != latest)
            {
                config.LastNotifiedVersion = latest;
                SaveConfig();
                NotifyUpdate();
            }
        }
        catch (Exception ex)
        {
            busy = false;
            string path = ErrorReporter.Write("Update check", ex);
            SetStatus("Check failed – report created", Theme.Red);
            ReportErrorBalloon("Update check failed", path);
        }
    }

    private void OpenSetup()
    {
        if (busy) return;
        if (form.InvokeRequired)
        {
            try { form.BeginInvoke(new Action(OpenSetup)); } catch { }
            return;
        }
        ShowMain();
        // Keep the controller busy while the modal assistant is open so tray actions
        // (Exit, Check, Repair) cannot interrupt a running setup.
        busy = true;
        UpdateUi();
        try
        {
            using (var setup = new SetupForm())
            {
                setup.ShowDialog(form);
            }
        }
        finally
        {
            busy = false;
        }
        config.SetupCompleted = true;
        SaveConfig();
        _ = CheckAsync(true);
    }

    private async Task RepairAsync(bool manual)
    {
        if (busy) return;
        await RepairInternalAsync(manual);
    }

    private async Task<bool> RepairInternalAsync(bool manual)
    {
        if (busy) return false;
        busy = true;
        SetStatus(manual ? "Repairing Spotify ..." : "Spotify update detected – repairing ...", Theme.Blue);
        bool ok = false;
        try
        {
            string inst = installed;
            if (string.IsNullOrEmpty(inst)) inst = await Task.Run(() => SpicetifyService.GetInstalledVersion());
            installed = inst;
            if (string.IsNullOrEmpty(inst)) throw new CommandException("Spicetify was not found: " + Paths.SpicetifyExeFallback, "");

            PatchInfo newPatch = await Task.Run(() => SpicetifyService.Repair(inst, msg => Logger.Log("[Repair] " + msg)));
            patch = newPatch;
            lastCheck = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            busy = false;
            ok = true;
            if (updateAvailable) SetStatus("Update available", Theme.Orange);
            else SetStatus("All up to date", Theme.Green);
            Logger.Log("Repair successful.");
            tray.ShowBalloonTip(8000, "Spotify repaired", "Spicetify is active again and Spotify has been restarted.", ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            busy = false;
            string output = (ex as CommandException)?.Output ?? "";
            string path = ErrorReporter.Write("Repair", ex, output);
            SetStatus("Repair failed – report created", Theme.Red);
            ReportErrorBalloon("Repair failed", path);
        }
        finally
        {
            busy = false;
            UpdateUi();
        }
        return ok;
    }

    private async Task InstallAsync()
    {
        if (busy) return;
        if (popup != null && !popup.IsDisposed) popup.Close();
        busy = true;
        SetStatus("Updating Spicetify ...", Theme.Blue);
        try
        {
            string oldVer = installed;
            var up = await Task.Run(() => SpicetifyService.Upgrade(oldVer, msg => Logger.Log("[Update] " + msg)));
            string newVer = up.NewVersion;
            if (string.IsNullOrEmpty(newVer))
                throw new CommandException("Could not read the Spicetify version after the update.", up.Output);
            installed = newVer;
            Logger.Log($"Spicetify version: {oldVer} -> {newVer}");

            if (!string.IsNullOrEmpty(latest) && Versions.Compare(latest, newVer) > 0)
                throw new CommandException($"Update failed: installed version is still v{newVer}, expected v{latest}.", up.Output);

            latest = newVer;

            PatchInfo pi = await Task.Run(() => SpicetifyService.GetPatchInfo(newVer));
            if (pi.SpotifyFound && pi.NeedsRepair)
            {
                SetStatus("Updating patch ...", Theme.Blue);
                await Task.Run(() => SpicetifyService.Repair(newVer, msg => Logger.Log("[Update/Repair] " + msg)));
                pi = await Task.Run(() => SpicetifyService.GetPatchInfo(newVer));
            }
            patch = pi;
            updateAvailable = false;
            lastCheck = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            config.LastNotifiedVersion = newVer;
            SaveConfig();
            busy = false;
            if (pi != null && !pi.SpotifyFound)
            {
                SetStatus("Spotify not found", Theme.Red);
                Logger.Log("Update successful: v" + newVer + " (Spotify not found, patch skipped)");
                tray.ShowBalloonTip(8000, "Spicetify updated", $"Version v{newVer} is installed. Spotify was not found, so the patch was skipped.", ToolTipIcon.Info);
            }
            else
            {
                SetStatus("All up to date", Theme.Green);
                Logger.Log("Update successful: v" + newVer);
                tray.ShowBalloonTip(8000, "Spicetify updated", $"Version v{newVer} is installed and Spotify is patched again.", ToolTipIcon.Info);
            }
        }
        catch (Exception ex)
        {
            busy = false;
            string output = (ex as CommandException)?.Output ?? "";
            try { installed = await Task.Run(() => SpicetifyService.GetInstalledVersion()); } catch { }
            string path = ErrorReporter.Write("Update", ex, output);
            SetStatus("Update failed – report created", Theme.Red);
            ReportErrorBalloon("Update failed", path);
        }
        finally
        {
            busy = false;
            UpdateUi();
        }
    }

    private void ExitApp()
    {
        if (Exiting) return;
        if (busy)
        {
            // Never terminate in the middle of a Spicetify patch/update.
            Logger.Log("Exit ignored: an update or repair is still running.");
            tray.ShowBalloonTip(8000, "Operation in progress", "Please wait until the current update or repair has finished.", ToolTipIcon.Info);
            return;
        }
        Exiting = true;
        Shutdown();
        try { form.Close(); form.Dispose(); } catch { }
        ExitThread();
    }

    /// <summary>Releases timers, tray icon and the single-instance listener. Safe to call once.</summary>
    private void Shutdown()
    {
        try { SaveConfig(); } catch { }
        try { checkTimer.Stop(); checkTimer.Dispose(); } catch { }
        try { showWait?.Unregister(null); } catch { }
        try { if (popup != null && !popup.IsDisposed) popup.Close(); } catch { }
        try { tray.Visible = false; tray.Dispose(); } catch { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try { tray?.Dispose(); } catch { }
            try { form?.Dispose(); } catch { }
        }
        base.Dispose(disposing);
    }
}

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        bool startHidden = args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase) || a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        bool forceSetup = args.Any(a => a.Equals("--setup", StringComparison.OrdinalIgnoreCase));

        using var mutex = new Mutex(true, "SpicetifyManager_SingleInstance_v1", out bool createdNew);
        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "SpicetifyManager_ShowWindow_v1");
        if (!createdNew)
        {
            try { showEvent.Set(); } catch { }
            return;
        }

        ApplicationConfiguration.Initialize();
        try
        {
            AppConfig cfg = ConfigStore.Load();
            if (forceSetup || !cfg.SetupCompleted)
            {
                // First run or "Set up ...": show the assistant before the main window.
                using (var setup = new SetupForm())
                {
                    setup.ShowDialog();
                }
                cfg = ConfigStore.Load();
                cfg.SetupCompleted = true;
                ConfigStore.Save(cfg);
                startHidden = false;
            }
            using var controller = new AppController(startHidden, showEvent);
            Application.Run(controller);
        }
        catch (Exception ex)
        {
            try
            {
                string path = ErrorReporter.Write("App startup", ex);
                MessageBox.Show("The app could not be started.\n\nError report:\n" + path,
                    "Spicetify Update & Repair", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
    }
}
