using System.Drawing.Drawing2D;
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

    private readonly ModernTopBar _topBar;
    private readonly FlowLayoutPanel _tabStrip = new();
    private readonly Panel _contentHost = new();
    private readonly StatusStrip _statusBar = new();
    private readonly ToolStripStatusLabel _statusNet = new();
    private readonly ToolStripStatusLabel _statusDrive = new();
    private readonly ToolStripStatusLabel _statusRam = new();

    private readonly List<Button> _tabButtons = new();
    private readonly Control?[] _views = new Control?[8];
    private int _activeIndex = -1;

    private static readonly string[] TabTitles =
    {
        "Library",
        "Install Queue",
        "Drivers",
        "Hardware",
        "Diagnostics",
        "History",
        "Storage",
        "Settings"
    };

    public MainForm(AppServices svc)
    {
        _svc = svc;
        _palette = ThemePalette.For(svc.Settings.Theme);

        var memProfile = MemoryProfileManager.Evaluate(svc.Settings.PerformanceProfile);
        if (svc.Settings.PerformanceProfile == PerformanceProfile.Auto)
        {
            svc.Settings.MaxConcurrentDownloads = memProfile.RecommendedMaxConcurrentDownloads;
            svc.Downloads.UpdateConcurrency(svc.Settings.MaxConcurrentDownloads);
        }

        Text = "Nepi Deploy — Technician Software Library";
        if (AppBrandAssets.AppIcon != null) Icon = AppBrandAssets.AppIcon;
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new Size(NativeUiHelpers.S(this, 900), NativeUiHelpers.S(this, 660));
        ClientSize = new Size(NativeUiHelpers.S(this, 1080), NativeUiHelpers.S(this, 820));
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.2f);

        _topBar = new ModernTopBar(_palette) { Dock = DockStyle.Top, Height = NativeUiHelpers.S(this, 68) };
        _topBar.SupportClicked += (_, _) => { using var dlg = new Dialogs.SupportDialog(_palette); dlg.ShowDialog(this); };

        BuildLayout();
        ApplyGlobalTheme();
        NavigateTo(0);

        Shown += (_, _) =>
        {
            MemoryProfileManager.TrimMemory();
            UpdateStatusBar();
            _ = _svc.RefreshInstalledStatusScanAsync();
        };

        Resize += (_, _) =>
        {
            if (WindowState == FormWindowState.Minimized)
            {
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
                        MessageBox.Show(this, $"Portable storage drive disconnected ({snap.BaseDirectory}). Reconnect your USB/external drive to continue.", "Drive Disconnected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    else if (_activeIndex >= 0 && _views[_activeIndex] is IRefreshableView rv)
                        rv.RefreshView();
                });
        };
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == WM_DEVICECHANGE)
        {
            _svc.Storage.GetHealthSnapshot(_svc.Settings.MinimumFreeSpaceMbWarning);
            UpdateStatusBar();
        }
    }

    public int ViewCount => _views.Length;
    public void NavigateForSmokeTest(int index) => NavigateTo(index);

    private void BuildLayout()
    {
        // Sleek horizontal pill tab bar directly under the brand header
        _tabStrip.Dock = DockStyle.Top;
        _tabStrip.AutoSize = true;
        _tabStrip.WrapContents = true;
        int padX = NativeUiHelpers.S(this, 24);
        _tabStrip.Padding = new Padding(padX, 0, padX, NativeUiHelpers.S(this, 6));

        for (int i = 0; i < TabTitles.Length; i++)
        {
            int idx = i;
            var btn = new Button
            {
                Text = TabTitles[i],
                UseMnemonic = false,
                FlatStyle = FlatStyle.Flat,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Height = NativeUiHelpers.S(this, 32),
                Padding = new Padding(NativeUiHelpers.S(this, 12), 0, NativeUiHelpers.S(this, 12), 0),
                Margin = new Padding(0, 0, NativeUiHelpers.S(this, 6), NativeUiHelpers.S(this, 4)),
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.Click += (_, _) => NavigateTo(idx);
            _tabButtons.Add(btn);
            _tabStrip.Controls.Add(btn);
        }

        _contentHost.Dock = DockStyle.Fill;

        _statusBar.SizingGrip = false;
        _statusNet.BorderSides = ToolStripStatusLabelBorderSides.Right;
        _statusDrive.Spring = true;
        _statusDrive.TextAlign = ContentAlignment.MiddleLeft;
        _statusRam.BorderSides = ToolStripStatusLabelBorderSides.Left;
        _statusBar.Items.AddRange(new ToolStripItem[] { _statusNet, _statusDrive, _statusRam });

        // WinForms dock order: Fill added first, then Top controls in reverse bottom-to-top
        Controls.Add(_contentHost);
        Controls.Add(_tabStrip);
        Controls.Add(_topBar);
        Controls.Add(_statusBar);
    }

    private void NavigateTo(int index)
    {
        if (index < 0 || index >= _views.Length) return;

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

        UpdateTabStyles();
        UpdateStatusBar();
    }

    private Control CreateView(int index) => index switch
    {
        0 => new UnifiedLibraryView(_svc, _palette, NavigateTo),
        1 => new InstallQueueView(_svc, _palette),
        2 => new DriverManagerView(_svc, _palette),
        3 => new HardwareInfoView(_svc, _palette),
        4 => new DiagnosticsBenchmarksView(_svc, _palette),
        5 => new HistoryView(_svc, _palette),
        6 => new StorageManagerView(_svc, _palette),
        7 => new SettingsView(_svc, _palette, ApplyGlobalTheme),
        _ => new UnifiedLibraryView(_svc, _palette, NavigateTo)
    };

    private void ApplyGlobalTheme()
    {
        _palette = ThemePalette.For(_svc.Settings.Theme);
        NativeUiHelpers.ApplyDarkTitleBar(this, _palette.IsDark);

        BackColor = _palette.WindowBg;
        ForeColor = _palette.TextPrimary;
        _tabStrip.BackColor = _palette.WindowBg;
        _contentHost.BackColor = _palette.WindowBg;
        _statusBar.BackColor = _palette.SidebarBg;
        _statusBar.ForeColor = _palette.TextSecondary;
        _topBar.ApplyTheme(_palette);

        foreach (var v in _views)
            if (v is IRefreshableView rv) rv.ApplyTheme(_palette);

        UpdateTabStyles();
        UpdateStatusBar();
    }

    private void UpdateTabStyles()
    {
        for (int i = 0; i < _tabButtons.Count; i++)
        {
            bool active = i == _activeIndex;
            var b = _tabButtons[i];
            b.BackColor = active ? _palette.MintSoftBg : _palette.SurfaceBg;
            b.ForeColor = active ? _palette.Mint : _palette.TextSecondary;
            b.FlatAppearance.BorderColor = active ? _palette.Mint : _palette.Border;
            b.FlatAppearance.MouseOverBackColor = _palette.SurfaceAltBg;
        }
    }

    private void UpdateStatusBar()
    {
        bool online = _svc.IsNetworkLikelyAvailable();
        var h = _svc.Storage.GetHealthSnapshot(_svc.Settings.MinimumFreeSpaceMbWarning);

        string drivePill = !h.IsDriveAvailable
            ? "Drive Disconnected"
            : h.IsRemovableOrExternal ? $"USB Connected ({h.DriveRoot.TrimEnd('\\')})" : $"Library Connected ({h.DriveRoot.TrimEnd('\\')})";
        _topBar.UpdateStatus(drivePill, h.IsDriveAvailable);

        _statusNet.Text = online ? " Online " : " Offline (Local USB) ";
        _statusNet.ForeColor = online ? _palette.Mint : _palette.Warning;

        _statusDrive.Text = h.IsDriveAvailable
            ? $"  {h.BaseDirectory}  •  {PackageMetadataHelpers.FormatBytes(h.AvailableFreeBytes)} free"
            : $"  DRIVE DISCONNECTED: {h.BaseDirectory}";

        var mem = MemoryProfileManager.Evaluate(_svc.Settings.PerformanceProfile);
        _statusRam.Text = $" RAM: {PackageMetadataHelpers.FormatBytes(mem.ProcessWorkingSetBytes)} ({mem.EffectiveProfile}) ";
    }
}

/// <summary>Custom-painted modern brand header matching the rounded cube tile + "NEPI DEPLOY" + green "USB Connected" pill.</summary>
internal sealed class ModernTopBar : Control
{
    private ThemePalette _p;
    private string _driveBadgeText = "USB Connected";
    private bool _driveOk = true;
    private Rectangle _rcSupport;

    public event EventHandler? SupportClicked;

    public ModernTopBar(ThemePalette p)
    {
        _p = p;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public void ApplyTheme(ThemePalette p) { _p = p; Invalidate(); }

    public void UpdateStatus(string badgeText, bool driveOk)
    {
        _driveBadgeText = badgeText;
        _driveOk = driveOk;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(_p.HeaderBg);

        int s(int px) => NativeUiHelpers.S(this, px);

        int iconSize = s(40);
        int iconY = (Height - iconSize) / 2;
        var iconRect = new Rectangle(s(26), iconY, iconSize, iconSize);
        if (AppBrandAssets.BrandLogo != null)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(AppBrandAssets.BrandLogo, iconRect);
        }
        else
        {
            NativeUiHelpers.DrawCubeBrandIcon(g, iconRect, _p.SurfaceAltBg, _p.TextPrimary);
        }

        using var fBrand = new Font("Segoe UI", 12f, FontStyle.Bold);
        using var fSub = new Font("Segoe UI", 8.6f);
        using var fPill = new Font("Segoe UI", 8.6f, FontStyle.Bold);

        int textX = s(26) + iconSize + s(12);
        var brandSz = TextRenderer.MeasureText("NEPI DEPLOY", fBrand);
        var subSz = TextRenderer.MeasureText("Technician software library", fSub);
        int textTop = Math.Max(4, (Height - (brandSz.Height + subSz.Height)) / 2);

        TextRenderer.DrawText(g, "NEPI DEPLOY", fBrand, new Point(textX, textTop), _p.TextPrimary, TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, "Technician software library", fSub, new Point(textX, textTop + brandSz.Height - s(2)), _p.TextSecondary, TextFormatFlags.NoPrefix);

        // Right-aligned pills dynamically measured so zero text ever clips at 125%/150%/175% DPI
        int pillH = s(30);
        int pillY = (Height - pillH) / 2;
        int rx = Width - s(26);

        int pillW = TextRenderer.MeasureText(_driveBadgeText, fPill).Width + s(24);
        var rcUsb = new Rectangle(rx - pillW, pillY, pillW, pillH);
        NativeUiHelpers.DrawPill(g, rcUsb, _driveBadgeText, fPill, _driveOk ? _p.MintSoftBg : _p.DangerSoftBg, _driveOk ? _p.Mint : _p.Danger);
        rx -= pillW + s(10);

        int supW = TextRenderer.MeasureText("Support", fPill).Width + s(24);
        _rcSupport = new Rectangle(rx - supW, pillY, supW, pillH);
        NativeUiHelpers.DrawPill(g, _rcSupport, "Support", fPill, _p.SurfaceBg, _p.TextSecondary);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Cursor = _rcSupport.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (_rcSupport.Contains(e.Location)) SupportClicked?.Invoke(this, EventArgs.Empty);
    }
}

internal static class AppBrandAssets
{
    public static Icon? AppIcon { get; } = LoadEmbeddedIcon();
    public static Image? BrandLogo { get; } = LoadEmbeddedLogo();

    private static Icon? LoadEmbeddedIcon()
    {
        try
        {
            using var s = typeof(AppBrandAssets).Assembly.GetManifestResourceStream("NepiDeploy.Assets.NepiDeploy.ico");
            if (s != null) return new Icon(s);
        }
        catch { }

        try
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exe) && File.Exists(exe))
                return Icon.ExtractAssociatedIcon(exe);
        }
        catch { }

        return null;
    }

    private static Image? LoadEmbeddedLogo()
    {
        try
        {
            using var s = typeof(AppBrandAssets).Assembly.GetManifestResourceStream("NepiDeploy.Assets.NepiDeploy.png");
            if (s == null) return null;
            using var tmp = Image.FromStream(s);
            return new Bitmap(tmp);
        }
        catch
        {
            return null;
        }
    }
}
