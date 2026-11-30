using NepiDeploy.App.Theme;
using NepiDeploy.App.Views;
using NepiDeploy.Core;
using NepiDeploy.Core.SystemInfo;

namespace NepiDeploy.App;

public sealed class MainForm : Form
{
    private const int WM_DEVICECHANGE = 0x0219;

    private readonly AppServices _svc;
    private ThemePalette _palette;
    private readonly Panel _sidebar = new();
    private readonly Panel _contentHost = new();
    private readonly StatusStrip _statusBar = new();
    private readonly ToolStripStatusLabel _statusMode = new();
    private readonly ToolStripStatusLabel _statusDrive = new();
    private readonly ToolStripStatusLabel _statusRam = new();
    private readonly List<Button> _navButtons = new();
    private readonly Control?[] _views = new Control?[10];
    private int _activeIndex = -1;

    private static readonly string[] NavTitles =
    {
        "Dashboard",
        "Software Catalog",
        "Downloads",
        "Installation Queue",
        "Driver Manager",
        "Hardware Information",
        "Diagnostics & Benchmarks",
        "Installed History",
        "Storage Manager",
        "Settings"
    };

    public MainForm(AppServices svc)
    {
        _svc = svc;
        _palette = ThemePalette.For(svc.Settings.Theme);

        // Apply Low-Memory / Balanced concurrency on startup if Auto
        var memProfile = MemoryProfileManager.Evaluate(svc.Settings.PerformanceProfile);
        if (svc.Settings.PerformanceProfile == PerformanceProfile.Auto)
        {
            svc.Settings.MaxConcurrentDownloads = memProfile.RecommendedMaxConcurrentDownloads;
            svc.Downloads.UpdateConcurrency(svc.Settings.MaxConcurrentDownloads);
        }

        Text = "Nepi Deploy — Portable Offline Technician Deployment Suite";
        MinimumSize = new Size(1060, 680);
        Size = new Size(1280, 780);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);

        BuildLayout();
        ApplyGlobalTheme();
        NavigateTo(0);

        Shown += (_, _) =>
        {
            // Trim single-file startup mapping pages so idle working set stays well under 80 MB!
            MemoryProfileManager.TrimMemory();
            UpdateStatusBar();
        };

        Resize += (_, _) =>
        {
            if (WindowState == FormWindowState.Minimized)
            {
                // Release working set aggressively when minimized (< 70 MB target!)
                MemoryProfileManager.TrimMemory();
                UpdateStatusBar();
            }
        };

        _svc.Storage.StorageStateChanged += (_, snap) =>
        {
            if (IsHandleCreated && !IsDisposed)
                BeginInvoke(() =>
                {
                    UpdateStatusBar();
                    if (!snap.IsDriveAvailable)
                        MessageBox.Show(this, $"External portable drive disconnected ({snap.BaseDirectory}). Reconnect the drive to resume offline deployment.", "Drive Disconnected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    else if (_activeIndex >= 0 && _views[_activeIndex] is IRefreshableView rv)
                        rv.RefreshView();
                });
        };
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        // Event-driven USB / External HDD connect & disconnect detection (ZERO polling CPU!)
        if (m.Msg == WM_DEVICECHANGE)
        {
            _svc.Storage.GetHealthSnapshot(_svc.Settings.MinimumFreeSpaceMbWarning);
            UpdateStatusBar();
        }
    }

    private void BuildLayout()
    {
        _sidebar.Dock = DockStyle.Left;
        _sidebar.Width = 220;
        _sidebar.Padding = new Padding(10, 14, 10, 12);

        var brand = new Label
        {
            Text = "NEPI DEPLOY",
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = 28,
            Padding = new Padding(8, 0, 0, 0)
        };
        var subBrand = new Label
        {
            Text = "Portable Technician Toolkit",
            Font = new Font("Segoe UI", 8.5f),
            Dock = DockStyle.Top,
            Height = 24,
            Padding = new Padding(8, 0, 0, 6),
            Tag = "secondary"
        };

        var navPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };

        for (int i = 0; i < NavTitles.Length; i++)
        {
            int index = i;
            var btn = new Button
            {
                Text = "  " + NavTitles[i],
                Width = 198,
                Height = 36,
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9.5f),
                Margin = new Padding(0, 2, 0, 2)
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += (_, _) => NavigateTo(index);
            _navButtons.Add(btn);
            navPanel.Controls.Add(btn);
        }

        var btnSupport = new Button
        {
            Text = "  Support Project",
            Dock = DockStyle.Bottom,
            Height = 34,
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Tag = "support"
        };
        btnSupport.FlatAppearance.BorderSize = 1;
        btnSupport.Click += (_, _) => { using var dlg = new Dialogs.SupportDialog(_palette); dlg.ShowDialog(this); };

        _sidebar.Controls.Add(navPanel);
        _sidebar.Controls.Add(btnSupport);
        _sidebar.Controls.Add(subBrand);
        _sidebar.Controls.Add(brand);

        _contentHost.Dock = DockStyle.Fill;

        _statusBar.SizingGrip = false;
        _statusMode.BorderSides = ToolStripStatusLabelBorderSides.Right;
        _statusDrive.Spring = true;
        _statusDrive.TextAlign = ContentAlignment.MiddleLeft;
        _statusRam.BorderSides = ToolStripStatusLabelBorderSides.Left;
        _statusBar.Items.AddRange(new ToolStripItem[] { _statusMode, _statusDrive, _statusRam });

        Controls.Add(_contentHost);
        Controls.Add(_sidebar);
        Controls.Add(_statusBar);
    }

    private void NavigateTo(int index)
    {
        if (index < 0 || index >= _views.Length) return;

        // Dispose inactive heavy view controls in Low-Memory (<=4GB) mode to keep RAM ultra-low
        var mem = MemoryProfileManager.Evaluate(_svc.Settings.PerformanceProfile);
        if (mem.AggressiveResourceCleanup && _activeIndex >= 0 && _activeIndex != index && _activeIndex != 0)
        {
            if (_views[_activeIndex] != null)
            {
                _contentHost.Controls.Remove(_views[_activeIndex]);
                _views[_activeIndex]!.Dispose();
                _views[_activeIndex] = null;
                MemoryProfileManager.TrimMemory();
            }
        }

        _activeIndex = index;
        var view = _views[index] ??= CreateView(index);

        _contentHost.SuspendLayout();
        foreach (Control c in _contentHost.Controls) c.Visible = false;
        if (!_contentHost.Controls.Contains(view)) _contentHost.Controls.Add(view);
        view.Visible = true;
        view.BringToFront();
        _contentHost.ResumeLayout();

        if (view is IRefreshableView rv) rv.RefreshView();

        UpdateNavHighlight();
        UpdateStatusBar();
    }

    private Control CreateView(int index) => index switch
    {
        0 => new DashboardView(_svc, _palette, NavigateTo, ToggleOperatingMode),
        1 => new CatalogView(_svc, _palette),
        2 => new DownloadsView(_svc, _palette),
        3 => new InstallQueueView(_svc, _palette),
        4 => new DriverManagerView(_svc, _palette),
        5 => new HardwareInfoView(_svc, _palette),
        6 => new DiagnosticsBenchmarksView(_svc, _palette),
        7 => new HistoryView(_svc, _palette),
        8 => new StorageManagerView(_svc, _palette),
        9 => new SettingsView(_svc, _palette, ApplyGlobalTheme),
        _ => new DashboardView(_svc, _palette, NavigateTo, ToggleOperatingMode)
    };

    private void ToggleOperatingMode()
    {
        _svc.Settings.Mode = _svc.Settings.Mode == OperatingMode.PrepareAndDownload
            ? OperatingMode.OfflineTechnician
            : OperatingMode.PrepareAndDownload;
        _svc.SaveSettings();
        _svc.Logger.Info("Mode", $"Switched operating mode to {_svc.Settings.Mode}");
        UpdateStatusBar();
        if (_activeIndex >= 0 && _views[_activeIndex] is IRefreshableView rv) rv.RefreshView();
    }

    private void ApplyGlobalTheme()
    {
        _palette = ThemePalette.For(_svc.Settings.Theme);
        NativeUiHelpers.ApplyDarkTitleBar(this, _palette.IsDark);

        BackColor = _palette.WindowBg;
        ForeColor = _palette.TextPrimary;
        _sidebar.BackColor = _palette.SidebarBg;
        _contentHost.BackColor = _palette.WindowBg;
        _statusBar.BackColor = _palette.SidebarBg;
        _statusBar.ForeColor = _palette.TextSecondary;

        foreach (Control c in _sidebar.Controls)
        {
            if (c is Label lbl)
                lbl.ForeColor = Equals(lbl.Tag, "secondary") ? _palette.TextSecondary : _palette.TextPrimary;
            else if (c is Button btn && Equals(btn.Tag, "support"))
            {
                btn.BackColor = _palette.SurfaceBg;
                btn.ForeColor = _palette.Accent;
                btn.FlatAppearance.BorderColor = _palette.Border;
                btn.FlatAppearance.MouseOverBackColor = _palette.NavActiveBg;
            }
        }

        foreach (var v in _views)
        {
            if (v is IRefreshableView rv) rv.ApplyTheme(_palette);
        }

        UpdateNavHighlight();
        UpdateStatusBar();
    }

    private void UpdateNavHighlight()
    {
        for (int i = 0; i < _navButtons.Count; i++)
        {
            var b = _navButtons[i];
            bool active = i == _activeIndex;
            b.BackColor = active ? _palette.NavActiveBg : _palette.SidebarBg;
            b.ForeColor = active ? _palette.Accent : _palette.TextPrimary;
            b.Font = new Font("Segoe UI", 9.5f, active ? FontStyle.Bold : FontStyle.Regular);
            b.FlatAppearance.MouseOverBackColor = _palette.NavActiveBg;
        }
    }

    private void UpdateStatusBar()
    {
        var isOff = _svc.Settings.Mode == OperatingMode.OfflineTechnician;
        _statusMode.Text = isOff ? " MODE B: OFFLINE TECHNICIAN " : " MODE A: PREPARE & DOWNLOAD ";
        _statusMode.ForeColor = isOff ? _palette.Success : _palette.Accent;

        var h = _svc.Storage.GetHealthSnapshot(_svc.Settings.MinimumFreeSpaceMbWarning);
        _statusDrive.Text = h.IsDriveAvailable
            ? $"  Library: {h.BaseDirectory} ({PackageMetadataHelpers.FormatBytes(h.AvailableFreeBytes)} free)"
            : $"  DRIVE DISCONNECTED: {h.BaseDirectory}";

        var mem = MemoryProfileManager.Evaluate(_svc.Settings.PerformanceProfile);
        _statusRam.Text = $" RAM: {PackageMetadataHelpers.FormatBytes(mem.ProcessWorkingSetBytes)} ({mem.EffectiveProfile}) ";
    }
}
