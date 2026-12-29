using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace SpicetifyManager;

public class UiState
{
    public string StatusText = "Starting ...";
    public Color StatusColor = Color.White;
    public string Installed = "";
    public string Latest = "";
    public string Spotify = "";
    public string Patch = "";
    public string LastCheck = "not checked yet";
    public bool Busy = false;
    public bool UpdateAvailable = false;
    public bool AutoStart = true;
}

public static class Theme
{
    public static readonly Color Bg = Color.FromArgb(23, 23, 33);
    public static readonly Color Card = Color.FromArgb(36, 36, 52);
    public static readonly Color CardHover = Color.FromArgb(52, 52, 74);
    public static readonly Color Text = Color.FromArgb(236, 236, 246);
    public static readonly Color Muted = Color.FromArgb(158, 158, 180);
    public static readonly Color Border = Color.FromArgb(62, 62, 86);
    public static readonly Color Green = Color.FromArgb(46, 204, 128);
    public static readonly Color Orange = Color.FromArgb(255, 172, 56);
    public static readonly Color Red = Color.FromArgb(245, 92, 92);
    public static readonly Color Blue = Color.FromArgb(96, 165, 255);
    public static readonly Color Accent = Color.FromArgb(30, 145, 90);
}

/// <summary>Scales the layout once to the actual Windows display scaling (e.g. 125%).</summary>
public class DpiForm : Form
{
    private float uiScale;
    protected Size DesignSize = Size.Empty;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyUiScale(DeviceDpi / 96f);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyUiScale(e.DeviceDpiNew / 96f);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // The monitor DPI may only be known once the window is shown (e.g. after the setup dialog).
        ApplyUiScale(DeviceDpi / 96f);
    }

    private void ApplyUiScale(float newScale)
    {
        if (newScale <= 0f) return;
        if (uiScale > 0f && Math.Abs(newScale - uiScale) < 0.001f) return;
        float factor = uiScale <= 0f ? newScale : newScale / uiScale;

        SuspendLayout();
        var all = new List<Control>();
        Collect(this, all);
        // Font sizes are specified in points and are already scaled by Windows,
        // so only positions, sizes and the window size are adjusted here.
        foreach (Control c in all) c.Bounds = ScaleRect(c.Bounds, factor);
        Size logical = DesignSize.IsEmpty ? ClientSize : DesignSize;
        ClientSize = new Size(
            (int)Math.Round(logical.Width * newScale),
            (int)Math.Round(logical.Height * newScale));
        uiScale = newScale;
        ResumeLayout(true);
    }

    private static void Collect(Control parent, List<Control> list)
    {
        foreach (Control c in parent.Controls)
        {
            list.Add(c);
            Collect(c, list);
        }
    }

    private static Rectangle ScaleRect(Rectangle r, float factor)
    {
        return new Rectangle(
            (int)Math.Round(r.X * factor),
            (int)Math.Round(r.Y * factor),
            Math.Max(1, (int)Math.Round(r.Width * factor)),
            Math.Max(1, (int)Math.Round(r.Height * factor)));
    }
}

public class MainForm : DpiForm
{
    private readonly Label lblStatus;
    private readonly Label lblInstalled, lblLatest, lblSpotify, lblPatch, lblLastCheck;
    private readonly Button btnCheck, btnInstall, btnRepair, btnLog, btnReports, btnSetup;
    private readonly CheckBox chkAutoStart;
    private bool settingCheckbox = false;

    public event Action CheckRequested;
    public event Action InstallRequested;
    public event Action RepairRequested;
    public event Action LogRequested;
    public event Action ReportsRequested;
    public event Action SetupRequested;
    public event Action<bool> AutoStartChanged;

    public MainForm()
    {
        AutoScaleMode = AutoScaleMode.None;
        Text = "Spicetify Update & Repair";
        DesignSize = new Size(580, 436);
        ClientSize = DesignSize;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = new Font("Segoe UI", 9.5f);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        Label lblTitle = new Label
        {
            Text = "Spicetify Update & Repair",
            Font = new Font("Segoe UI", 20f, FontStyle.Bold),
            ForeColor = Theme.Text,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(22, 16)
        };
        Controls.Add(lblTitle);

        Label lblSub = new Label
        {
            Text = "Detect updates, install them and repair Spotify automatically.",
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = Theme.Muted,
            AutoSize = true,
            Location = new Point(25, 58)
        };
        Controls.Add(lblSub);

        btnSetup = MakeButton("Set up…", new Point(448, 22), new Size(108, 30));
        btnSetup.Font = new Font("Segoe UI", 9f);
        btnSetup.Click += (s, e) => SetupRequested?.Invoke();
        Controls.Add(btnSetup);

        lblStatus = new Label
        {
            Text = "Starting ...",
            Font = new Font("Segoe UI", 15f, FontStyle.Bold),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(23, 92)
        };
        Controls.Add(lblStatus);

        Panel line = new Panel { BackColor = Theme.Border, Location = new Point(24, 134), Size = new Size(532, 1) };
        Controls.Add(line);

        lblInstalled = MakeInfoLabel(144);
        lblLatest = MakeInfoLabel(172);
        lblSpotify = MakeInfoLabel(200);
        lblPatch = MakeInfoLabel(228);
        lblLastCheck = MakeInfoLabel(256);

        btnCheck = MakeButton("Check for updates", new Point(24, 306), new Size(170, 38));
        btnCheck.Click += (s, e) => CheckRequested?.Invoke();
        Controls.Add(btnCheck);

        btnInstall = MakeButton("Install now", new Point(203, 306), new Size(170, 38));
        btnInstall.BackColor = Theme.Accent;
        btnInstall.FlatAppearance.BorderColor = Theme.Green;
        btnInstall.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        btnInstall.Click += (s, e) => InstallRequested?.Invoke();
        Controls.Add(btnInstall);

        btnRepair = MakeButton("Repair Spotify", new Point(382, 306), new Size(174, 38));
        btnRepair.Click += (s, e) => RepairRequested?.Invoke();
        Controls.Add(btnRepair);

        btnLog = MakeButton("Open log", new Point(24, 356), new Size(140, 32));
        btnLog.Click += (s, e) => LogRequested?.Invoke();
        Controls.Add(btnLog);

        btnReports = MakeButton("Error reports", new Point(172, 356), new Size(140, 32));
        btnReports.Click += (s, e) => ReportsRequested?.Invoke();
        Controls.Add(btnReports);

        chkAutoStart = new CheckBox
        {
            Text = "Start with Windows",
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(330, 361),
            FlatStyle = FlatStyle.Flat
        };
        chkAutoStart.FlatAppearance.BorderColor = Theme.Muted;
        chkAutoStart.CheckedChanged += (s, e) => { if (!settingCheckbox) AutoStartChanged?.Invoke(chkAutoStart.Checked); };
        Controls.Add(chkAutoStart);

        Label lblFooter = new Label
        {
            Text = "Checks GitHub at startup and every 6 hours · notifies you about new versions automatically",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Theme.Muted,
            AutoSize = true,
            Location = new Point(25, 404)
        };
        Controls.Add(lblFooter);
    }

    private Label MakeInfoLabel(int y)
    {
        Label l = new Label
        {
            Text = "",
            Font = new Font("Segoe UI", 10f),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(26, y)
        };
        Controls.Add(l);
        return l;
    }

    private Button MakeButton(string text, Point location, Size size)
    {
        var b = new Button
        {
            Text = text,
            Location = location,
            Size = size,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Card,
            ForeColor = Theme.Text,
            Font = new Font("Segoe UI", 9.5f),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            TabStop = false
        };
        b.FlatAppearance.BorderColor = Theme.Border;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.MouseOverBackColor = Theme.CardHover;
        b.FlatAppearance.MouseDownBackColor = Theme.Card;
        return b;
    }

    public void ApplyState(UiState s)
    {
        if (InvokeRequired) { BeginInvoke(new Action<UiState>(ApplyState), s); return; }
        lblStatus.Text = s.StatusText;
        lblStatus.ForeColor = s.StatusColor;
        lblInstalled.Text = "Installed:   Spicetify " + (string.IsNullOrEmpty(s.Installed) ? "?" : "v" + s.Installed);
        lblLatest.Text = "Latest version:   " + (string.IsNullOrEmpty(s.Latest) ? "?" : "v" + s.Latest);
        lblSpotify.Text = "Spotify:   " + (string.IsNullOrEmpty(s.Spotify) ? "?" : s.Spotify);
        lblPatch.Text = "Patch:   " + (string.IsNullOrEmpty(s.Patch) ? "?" : s.Patch);
        lblLastCheck.Text = "Last check:   " + s.LastCheck;
        lblPatch.ForeColor = s.Patch != null && s.Patch.StartsWith("active", StringComparison.OrdinalIgnoreCase) ? Theme.Green : Theme.Orange;
        bool canInstall = s.UpdateAvailable && !s.Busy;
        btnInstall.Enabled = canInstall;
        btnInstall.BackColor = canInstall ? Theme.Accent : Theme.Card;
        btnInstall.ForeColor = canInstall ? Color.White : Theme.Muted;
        btnInstall.FlatAppearance.BorderColor = canInstall ? Theme.Green : Theme.Border;
        btnInstall.FlatAppearance.MouseOverBackColor = canInstall ? Color.FromArgb(24, 122, 74) : Theme.Card;
        btnInstall.FlatAppearance.MouseDownBackColor = Theme.Card;
        btnInstall.Cursor = canInstall ? Cursors.Hand : Cursors.Default;
        btnCheck.Enabled = !s.Busy;
        btnRepair.Enabled = !s.Busy;
        settingCheckbox = true;
        chkAutoStart.Checked = s.AutoStart;
        settingCheckbox = false;
        Cursor = s.Busy ? Cursors.AppStarting : Cursors.Default;
    }
}

public class UpdatePopup : DpiForm
{
    private readonly System.Windows.Forms.Timer closeTimer;
    public event Action InstallClicked;

    public UpdatePopup(string installed, string latest)
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Theme.Card;
        DesignSize = new Size(410, 156);
        ClientSize = DesignSize;
        Font = new Font("Segoe UI", 9.5f);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        Label title = new Label
        {
            Text = "New Spicetify version available",
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(18, 14)
        };
        Controls.Add(title);

        Label text = new Label
        {
            Text = $"v{latest} is available (installed: v{installed}).\nUpdate now and re-patch Spotify?",
            ForeColor = Theme.Muted,
            AutoSize = false,
            Size = new Size(376, 42),
            Location = new Point(18, 46)
        };
        Controls.Add(text);

        Button btnInstall = new Button
        {
            Text = "Install now",
            Location = new Point(18, 100),
            Size = new Size(190, 38),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Accent,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        btnInstall.FlatAppearance.BorderColor = Theme.Green;
        btnInstall.Click += (s, e) => { Close(); InstallClicked?.Invoke(); };
        Controls.Add(btnInstall);

        Button btnLater = new Button
        {
            Text = "Later",
            Location = new Point(216, 100),
            Size = new Size(176, 38),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Card,
            ForeColor = Theme.Text,
            Font = new Font("Segoe UI", 9.5f),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        btnLater.FlatAppearance.BorderColor = Theme.Border;
        btnLater.FlatAppearance.MouseOverBackColor = Theme.CardHover;
        btnLater.Click += (s, e) => Close();
        Controls.Add(btnLater);

        closeTimer = new System.Windows.Forms.Timer { Interval = 45000 };
        closeTimer.Tick += (s, e) => { closeTimer.Stop(); Close(); };
        closeTimer.Start();

        FormClosed += (s, e) => { closeTimer.Stop(); closeTimer.Dispose(); };
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        float scale = DeviceDpi / 96f;
        ClientSize = new Size((int)Math.Round(410 * scale), (int)Math.Round(156 * scale));
        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(wa.Right - Width - 14, wa.Bottom - Height - 14);
        Invalidate();
        Update();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Green, 1.5f);
        e.Graphics.DrawRectangle(pen, 1, 1, Width - 3, Height - 3);
    }
}

/// <summary>First-run setup assistant: checks Spotify &amp; Spicetify and sets up anything that is missing.</summary>
public class SetupForm : DpiForm
{
    private const string SpotifyDownloadUrl = "https://www.spotify.com/download/windows/";

    private readonly Label lblSpotify, lblSpicetify, lblPatch, lblMessage;
    private readonly Button btnPrimary, btnRefresh, btnClose;

    private bool busy;
    private string progress = "";
    private bool spotifyFound;
    private bool storeSpotify;
    private string spotifyVersion = "";
    private bool spicetifyFound;
    private string spicetifyVersion = "";
    private bool patchActive;
    private string patchBundle = "";
    private string lastError = "";
    private string errorPath = "";

    private bool AllReady => spotifyFound && spicetifyFound && patchActive;

    public SetupForm()
    {
        AutoScaleMode = AutoScaleMode.None;
        Text = "Setup – Spicetify Update & Repair";
        DesignSize = new Size(560, 432);
        ClientSize = DesignSize;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = new Font("Segoe UI", 9.5f);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        Label lblTitle = new Label
        {
            Text = "Setup",
            Font = new Font("Segoe UI", 19f, FontStyle.Bold),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(22, 14)
        };
        Controls.Add(lblTitle);

        Label lblSub = new Label
        {
            Text = "Checks Spotify and Spicetify and sets up anything that is missing.",
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = Theme.Muted,
            AutoSize = true,
            Location = new Point(25, 54)
        };
        Controls.Add(lblSub);

        int rowY = 94;
        lblSpotify = MakeRow("Spotify", ref rowY);
        lblSpicetify = MakeRow("Spicetify", ref rowY);
        lblPatch = MakeRow("Spotify patch", ref rowY);

        Panel line = new Panel { BackColor = Theme.Border, Location = new Point(24, 212), Size = new Size(512, 1) };
        Controls.Add(line);

        lblMessage = new Label
        {
            Text = "Checking Spotify and Spicetify ...",
            Font = new Font("Segoe UI", 9.75f),
            ForeColor = Theme.Text,
            AutoSize = false,
            Location = new Point(25, 226),
            Size = new Size(510, 124)
        };
        Controls.Add(lblMessage);

        btnPrimary = MakeButton("Set up now", new Point(24, 368), new Size(200, 40));
        btnPrimary.Font = new Font("Segoe UI", 9.75f, FontStyle.Bold);
        btnPrimary.Click += async (s, e) => await PrimaryAsync();
        Controls.Add(btnPrimary);

        btnRefresh = MakeButton("Check again", new Point(236, 368), new Size(140, 40));
        btnRefresh.Click += async (s, e) => await RefreshAsync(true);
        Controls.Add(btnRefresh);

        btnClose = MakeButton("Close", new Point(436, 368), new Size(100, 40));
        btnClose.Click += (s, e) => Close();
        Controls.Add(btnClose);
        CancelButton = btnClose;

        FormClosing += (s, e) => { if (busy) e.Cancel = true; };
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // Always center on the primary screen (independent of where the mouse currently is).
        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
        await RefreshAsync(false);
    }

    private Label MakeRow(string name, ref int y)
    {
        Label title = new Label
        {
            Text = name,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(26, y)
        };
        Controls.Add(title);

        Label status = new Label
        {
            Text = "…",
            Font = new Font("Segoe UI", 10f),
            ForeColor = Theme.Muted,
            AutoSize = true,
            Location = new Point(164, y + 2)
        };
        Controls.Add(status);
        y += 38;
        return status;
    }

    private Button MakeButton(string text, Point location, Size size)
    {
        var b = new Button
        {
            Text = text,
            Location = location,
            Size = size,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Card,
            ForeColor = Theme.Text,
            Font = new Font("Segoe UI", 9.5f),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            TabStop = false
        };
        b.FlatAppearance.BorderColor = Theme.Border;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.MouseOverBackColor = Theme.CardHover;
        b.FlatAppearance.MouseDownBackColor = Theme.Card;
        return b;
    }

    private static (bool Spotify, bool Store, string SpotifyVer, bool Spicetify, string SpicetifyVer, bool Active, string Bundle) Detect()
    {
        string inst = SpicetifyService.GetInstalledVersion();
        PatchInfo pi = SpicetifyService.GetPatchInfo(inst);
        bool store = !pi.SpotifyFound && Paths.IsStoreSpotifyInstalled();
        bool active = pi.SpotifyFound && !string.IsNullOrEmpty(inst) && !pi.NeedsRepair;
        return (pi.SpotifyFound, store, pi.SpotifyVersion ?? "", !string.IsNullOrEmpty(inst), inst, active, pi.BundleVersion ?? "");
    }

    private async Task RefreshAsync(bool clearError)
    {
        if (busy) return;
        busy = true;
        progress = "Checking Spotify and Spicetify ...";
        UpdateUi();
        try
        {
            var d = await Task.Run(() => Detect());
            spotifyFound = d.Spotify;
            storeSpotify = d.Store;
            spotifyVersion = d.SpotifyVer;
            spicetifyFound = d.Spicetify;
            spicetifyVersion = d.SpicetifyVer;
            patchActive = d.Active;
            patchBundle = d.Bundle;
            if (clearError)
            {
                lastError = "";
                errorPath = "";
            }
        }
        catch (Exception ex)
        {
            Logger.Log("[Setup] Check failed: " + ex.Message);
            lastError = ex.Message;
            errorPath = "";
        }
        finally
        {
            busy = false;
            progress = "";
        }
        ApplyDetection();
    }

    private void ApplyDetection()
    {
        if (spotifyFound)
        {
            lblSpotify.Text = "✓ Installed" + (string.IsNullOrEmpty(spotifyVersion) ? "" : $" (v{spotifyVersion})");
            lblSpotify.ForeColor = Theme.Green;
        }
        else if (storeSpotify)
        {
            lblSpotify.Text = "⚠ Microsoft Store version only";
            lblSpotify.ForeColor = Theme.Orange;
        }
        else
        {
            lblSpotify.Text = "✗ Not found";
            lblSpotify.ForeColor = Theme.Red;
        }

        if (spicetifyFound)
        {
            lblSpicetify.Text = $"✓ Installed (v{spicetifyVersion})";
            lblSpicetify.ForeColor = Theme.Green;
        }
        else
        {
            lblSpicetify.Text = "✗ Not found";
            lblSpicetify.ForeColor = Theme.Red;
        }

        if (!spotifyFound)
        {
            lblPatch.Text = "– Spotify missing";
            lblPatch.ForeColor = Theme.Muted;
        }
        else if (!spicetifyFound)
        {
            lblPatch.Text = "– Spicetify missing";
            lblPatch.ForeColor = Theme.Muted;
        }
        else if (patchActive)
        {
            lblPatch.Text = $"✓ Active (Spicetify v{patchBundle})";
            lblPatch.ForeColor = Theme.Green;
        }
        else
        {
            lblPatch.Text = "⚠ Not set up yet";
            lblPatch.ForeColor = Theme.Orange;
        }

        UpdateUi();
    }

    private void SetPrimaryStyle(Color back, Color fore, Color border, Color hover, bool enabled)
    {
        btnPrimary.BackColor = back;
        btnPrimary.ForeColor = fore;
        btnPrimary.FlatAppearance.BorderColor = border;
        btnPrimary.FlatAppearance.MouseOverBackColor = enabled ? hover : back;
        btnPrimary.FlatAppearance.MouseDownBackColor = back;
        btnPrimary.Cursor = enabled ? Cursors.Hand : Cursors.Default;
    }

    private void UpdateUi()
    {
        if (busy)
        {
            btnPrimary.Enabled = false;
            btnRefresh.Enabled = false;
            btnClose.Enabled = false;
            SetPrimaryStyle(Theme.Card, Theme.Muted, Theme.Border, Theme.Card, false);
            btnPrimary.Text = "Please wait ...";
            lblMessage.ForeColor = Theme.Muted;
            lblMessage.Text = string.IsNullOrEmpty(progress) ? "One moment ..." : progress;
            Cursor = Cursors.AppStarting;
            return;
        }

        btnPrimary.Enabled = true;
        btnRefresh.Enabled = true;
        btnClose.Enabled = true;
        Cursor = Cursors.Default;
        lblMessage.ForeColor = Theme.Text;

        if (!spotifyFound)
        {
            btnPrimary.Text = "Download Spotify";
            SetPrimaryStyle(Theme.CardHover, Theme.Text, Theme.Border, Theme.Card, true);
            if (storeSpotify)
                lblMessage.Text = "This PC only has the Microsoft Store version of Spotify, which Spicetify does not support.\n\nPlease install Spotify from the official website (spotify.com/download) and then click \"Check again\". The \"Download Spotify\" button opens the page in your browser.";
            else
                lblMessage.Text = "Spotify was not found. Please install Spotify from the official website (important: the version from spotify.com, not from the Microsoft Store) and then click \"Check again\".\n\nThe \"Download Spotify\" button opens the download page in your browser.";
        }
        else
        {
            SetPrimaryStyle(Theme.Accent, Color.White, Theme.Green, Color.FromArgb(24, 122, 74), true);
            if (AllReady)
            {
                btnPrimary.Text = "Finish";
                lblMessage.Text = "Everything is set up: Spicetify is up to date and Spotify is patched.\n\nClick \"Finish\" to start the app. New Spicetify updates will be checked automatically from now on, and Spotify updates will be repaired automatically.";
            }
            else if (!spicetifyFound)
            {
                btnPrimary.Text = "Set up now";
                lblMessage.Text = "Spotify is installed, but Spicetify is missing. Click \"Set up now\": the app downloads the official Spicetify CLI from GitHub, patches Spotify and then starts it.";
            }
            else
            {
                btnPrimary.Text = "Set up now";
                lblMessage.Text = "Spicetify is installed, but the Spotify patch is not active yet (or does not match). Click \"Set up now\": Spotify will be closed, re-patched and started again.";
            }
        }

        if (!string.IsNullOrEmpty(lastError) && !AllReady)
        {
            string shortError = lastError.Length > 180 ? lastError.Substring(0, 177) + "..." : lastError;
            lblMessage.ForeColor = Theme.Red;
            lblMessage.Text = "Setup failed:\n" + shortError +
                              (string.IsNullOrEmpty(errorPath) ? "" : "\n\nError report: " + Path.GetFileName(errorPath));
        }
    }

    private async Task PrimaryAsync()
    {
        if (busy) return;
        if (!spotifyFound)
        {
            try
            {
                Process.Start(new ProcessStartInfo(SpotifyDownloadUrl) { UseShellExecute = true });
                Logger.Log("[Setup] Spotify download page opened.");
            }
            catch (Exception ex)
            {
                Logger.Log("[Setup] Could not open browser: " + ex.Message);
            }
            return;
        }
        if (AllReady)
        {
            DialogResult = DialogResult.OK;
            Close();
            return;
        }
        await RunSetupAsync();
    }

    private async Task RunSetupAsync()
    {
        busy = true;
        lastError = "";
        errorPath = "";
        progress = "Starting setup ...";
        UpdateUi();
        try
        {
            await Task.Run(() =>
            {
                void Log(string m)
                {
                    Logger.Log("[Setup] " + m);
                    progress = m;
                    try
                    {
                        if (IsHandleCreated && !IsDisposed)
                            BeginInvoke(new Action(UpdateUi));
                    }
                    catch { }
                }

                string inst = SpicetifyService.GetInstalledVersion();
                if (string.IsNullOrEmpty(inst))
                {
                    SpicetifyService.InstallSpicetify(Log);
                    inst = SpicetifyService.GetInstalledVersion();
                    if (string.IsNullOrEmpty(inst))
                        throw new CommandException("Spicetify was installed, but its version could not be read.", "");
                }

                PatchInfo pi = SpicetifyService.GetPatchInfo(inst);
                if (!pi.SpotifyFound)
                    throw new CommandException("Spotify was not found: " + Paths.SpotifyExe, "");
                if (pi.NeedsRepair)
                    SpicetifyService.Repair(inst, Log, true);
                else
                    Log("Everything is already set up.");
            });
            Logger.Log("[Setup] Setup complete.");
        }
        catch (Exception ex)
        {
            string output = (ex as CommandException)?.Output ?? "";
            errorPath = ErrorReporter.Write("Setup", ex, output);
            lastError = ex.Message;
            Logger.Log("[Setup] Failed: " + ex.Message);
        }
        finally
        {
            busy = false;
            progress = "";
        }
        await RefreshAsync(false);
    }
}
