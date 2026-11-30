using System.Diagnostics;
using NepiDeploy.App.Theme;
using NepiDeploy.Core;
using NepiDeploy.Core.Security;
using NepiDeploy.Core.SystemInfo;

namespace NepiDeploy.App.Views;

public interface IRefreshableView
{
    void RefreshView();
    void ApplyTheme(ThemePalette palette);
}

public sealed class DashboardView : UserControl, IRefreshableView
{
    private readonly AppServices _svc;
    private readonly Action<int> _navigateTo;
    private readonly Action _toggleMode;
    private ThemePalette _palette;

    private readonly Label _lblModeBanner = new();
    private readonly Label _lblDriveBanner = new();
    private readonly Label _lblAdminBanner = new();
    private readonly Button _btnRestartAdmin;
    private readonly Button _btnToggleMode;
    private readonly Label _valCatalog = new();
    private readonly Label _valDownloaded = new();
    private readonly Label _valOfflineReady = new();
    private readonly Label _valStorageUsed = new();
    private readonly Label _valStorageFree = new();
    private readonly Label _valMemory = new();
    private readonly DoubleBufferedListView _lvRecent = new();
    private readonly DoubleBufferedListView _lvDownloads = new();
    private readonly List<Panel> _kpiCards = new();

    public DashboardView(AppServices svc, ThemePalette palette, Action<int> navigateTo, Action toggleMode)
    {
        _svc = svc;
        _palette = palette;
        _navigateTo = navigateTo;
        _toggleMode = toggleMode;
        Dock = DockStyle.Fill;
        Padding = new Padding(20);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Header & Mode bar
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Drive & Admin alerts
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // KPI cards
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Quick actions
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // Split tables

        // 1. Header bar
        var header = new Panel { Dock = DockStyle.Top, Height = 52 };
        var title = new Label
        {
            Text = "Dashboard",
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(0, 4)
        };
        _lblModeBanner.AutoSize = true;
        _lblModeBanner.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        _lblModeBanner.Location = new Point(150, 12);

        _btnToggleMode = NativeUiHelpers.CreateStyledButton("Switch Mode", palette, primary: true);
        _btnToggleMode.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnToggleMode.Location = new Point(header.Width - 180, 8);
        _btnToggleMode.Width = 175;
        _btnToggleMode.Click += (_, _) => _toggleMode();

        header.Controls.AddRange(new Control[] { title, _lblModeBanner, _btnToggleMode });
        root.Controls.Add(header, 0, 0);

        // 2. Status alerts (Drive + Elevation)
        var alerts = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        _lblDriveBanner.AutoSize = true;
        _lblDriveBanner.Padding = new Padding(0, 2, 0, 4);

        var adminFlow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        _lblAdminBanner.AutoSize = true;
        _lblAdminBanner.Padding = new Padding(0, 6, 8, 4);
        _btnRestartAdmin = NativeUiHelpers.CreateStyledButton("Restart as Administrator", palette);
        _btnRestartAdmin.Click += (_, _) => RestartAsAdmin();
        adminFlow.Controls.AddRange(new Control[] { _lblAdminBanner, _btnRestartAdmin });

        alerts.Controls.AddRange(new Control[] { _lblDriveBanner, adminFlow });
        root.Controls.Add(alerts, 0, 1);

        // 3. Compact KPI row (6 lightweight cards — zero gradients or heavy shadows)
        var kpiGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 86,
            ColumnCount = 6,
            RowCount = 1,
            Margin = new Padding(0, 10, 0, 10)
        };
        for (int i = 0; i < 6; i++) kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6f));

        kpiGrid.Controls.Add(BuildKpiCard("Catalog Packages", _valCatalog), 0, 0);
        kpiGrid.Controls.Add(BuildKpiCard("Downloaded Files", _valDownloaded), 1, 0);
        kpiGrid.Controls.Add(BuildKpiCard("Offline-Ready Apps", _valOfflineReady), 2, 0);
        kpiGrid.Controls.Add(BuildKpiCard("Library Storage", _valStorageUsed), 3, 0);
        kpiGrid.Controls.Add(BuildKpiCard("Free Drive Space", _valStorageFree), 4, 0);
        kpiGrid.Controls.Add(BuildKpiCard("RAM / Profile", _valMemory), 5, 0);
        root.Controls.Add(kpiGrid, 0, 2);

        // 4. Quick technician actions
        var quickFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 4, 0, 10) };
        var bCat = NativeUiHelpers.CreateStyledButton("Browse Software Catalog", palette, primary: true);
        bCat.Click += (_, _) => _navigateTo(1);
        var bOff = NativeUiHelpers.CreateStyledButton("Office Offline Builder (ODT)", palette);
        bOff.Click += (_, _) => { using var dlg = new Dialogs.OfficeDeploymentDialog(_svc, _palette); dlg.ShowDialog(this); RefreshView(); };
        var bHw = NativeUiHelpers.CreateStyledButton("Inspect Hardware", palette);
        bHw.Click += (_, _) => _navigateTo(5);
        var bDrv = NativeUiHelpers.CreateStyledButton("Driver Manager", palette);
        bDrv.Click += (_, _) => _navigateTo(4);
        var bDiag = NativeUiHelpers.CreateStyledButton("Diagnostics & Benchmarks", palette);
        bDiag.Click += (_, _) => _navigateTo(6);
        var bRef = NativeUiHelpers.CreateStyledButton("Refresh Status", palette);
        bRef.Click += (_, _) => RefreshView();
        quickFlow.Controls.AddRange(new Control[] { bCat, bOff, bHw, bDrv, bDiag, bRef });
        root.Controls.Add(quickFlow, 0, 3);

        // 5. Lower Split: Download Activity & Recent Installations
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        split.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        split.Controls.Add(new Label { Text = "Download Activity", Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), AutoSize = true, Padding = new Padding(0, 4, 0, 6) }, 0, 0);
        split.Controls.Add(new Label { Text = "Recent Installations", Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), AutoSize = true, Padding = new Padding(8, 4, 0, 6) }, 1, 0);

        _lvDownloads.Dock = DockStyle.Fill;
        _lvDownloads.Columns.Add("Package", 190);
        _lvDownloads.Columns.Add("Status", 120);
        _lvDownloads.Columns.Add("Progress", 120);
        split.Controls.Add(_lvDownloads, 0, 1);

        _lvRecent.Dock = DockStyle.Fill;
        _lvRecent.Margin = new Padding(8, 0, 0, 0);
        _lvRecent.Columns.Add("Application", 170);
        _lvRecent.Columns.Add("Version", 90);
        _lvRecent.Columns.Add("Status", 130);
        _lvRecent.Columns.Add("Time", 110);
        split.Controls.Add(_lvRecent, 1, 1);

        root.Controls.Add(split, 0, 4);
        Controls.Add(root);
        ApplyTheme(palette);
    }

    private Panel BuildKpiCard(string title, Label valueLabel)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 8, 0),
            Padding = new Padding(12, 10, 10, 10),
            BorderStyle = BorderStyle.FixedSingle
        };
        var lblTitle = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 20,
            Font = new Font("Segoe UI", 8.5f),
            Tag = "secondary"
        };
        valueLabel.Dock = DockStyle.Fill;
        valueLabel.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
        valueLabel.TextAlign = ContentAlignment.MiddleLeft;
        card.Controls.Add(valueLabel);
        card.Controls.Add(lblTitle);
        _kpiCards.Add(card);
        return card;
    }

    public void RefreshView()
    {
        bool isOffline = _svc.Settings.Mode == OperatingMode.OfflineTechnician;
        _lblModeBanner.Text = isOffline
            ? "[MODE B: OFFLINE TECHNICIAN — ALL NETWORK BLOCKED]"
            : "[MODE A: PREPARE & DOWNLOAD — INTERNET ENABLED]";
        _lblModeBanner.ForeColor = isOffline ? _palette.Success : _palette.Accent;
        _btnToggleMode.Text = isOffline ? "Switch to Mode A (Online)" : "Switch to Mode B (Offline)";

        var storage = _svc.Storage.GetHealthSnapshot(_svc.Settings.MinimumFreeSpaceMbWarning);
        _lblDriveBanner.Text = storage.IsDriveAvailable
            ? $"Portable Library: {storage.BaseDirectory}  |  Drive: {storage.DriveRoot} ({storage.DriveVolumeLabel}, {storage.DriveTypeName})" +
              (storage.IsLowSpace ? "  [LOW FREE SPACE WARNING]" : "")
            : $"STORAGE DISCONNECTED: {storage.BaseDirectory} — Reconnect your external drive!";
        _lblDriveBanner.ForeColor = !storage.IsDriveAvailable ? _palette.Danger : (storage.IsLowSpace ? _palette.Warning : _palette.TextSecondary);

        bool isAdmin = FileVerificationService.IsRunningAsAdministrator();
        _lblAdminBanner.Text = isAdmin
            ? "Privileges: Running as Administrator (full deployment & driver installation enabled)."
            : "Privileges: Standard User (browsing/downloading OK; software & driver installs require Administrator).";
        _lblAdminBanner.ForeColor = isAdmin ? _palette.Success : _palette.Warning;
        _btnRestartAdmin.Visible = !isAdmin;

        var downloaded = _svc.Storage.LoadDownloadedLibrary();
        var distinctOfflineApps = downloaded.Select(d => d.PackageId).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var mem = MemoryProfileManager.Evaluate(_svc.Settings.PerformanceProfile);

        _valCatalog.Text = _svc.Catalog.TotalCount.ToString();
        _valDownloaded.Text = downloaded.Count.ToString();
        _valOfflineReady.Text = distinctOfflineApps.ToString();
        _valStorageUsed.Text = PackageMetadataHelpers.FormatBytes(storage.PackagesOccupiedBytes);
        _valStorageFree.Text = storage.IsDriveAvailable ? PackageMetadataHelpers.FormatBytes(storage.AvailableFreeBytes) : "Offline";
        _valMemory.Text = $"{PackageMetadataHelpers.FormatBytes(mem.ProcessWorkingSetBytes)} ({mem.EffectiveProfile})";

        _lvDownloads.BeginUpdate();
        _lvDownloads.Items.Clear();
        foreach (var d in _svc.Downloads.GetQueueSnapshot().TakeLast(15).Reverse())
        {
            var lvi = new ListViewItem(d.PackageName);
            lvi.SubItems.Add(d.Status.ToString());
            lvi.SubItems.Add(d.TotalBytes > 0 ? $"{d.ProgressPercent:0.0}%" : d.StatusMessage);
            _lvDownloads.Items.Add(lvi);
        }
        _lvDownloads.EndUpdate();

        _lvRecent.BeginUpdate();
        _lvRecent.Items.Clear();
        foreach (var h in _svc.Reporting.LoadInstallHistory(15))
        {
            var lvi = new ListViewItem(h.PackageName);
            lvi.SubItems.Add(h.Version);
            lvi.SubItems.Add(h.Status.ToString());
            lvi.SubItems.Add(h.CompletedAtUtc.ToLocalTime().ToString("MM-dd HH:mm"));
            _lvRecent.Items.Add(lvi);
        }
        _lvRecent.EndUpdate();
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        foreach (var card in _kpiCards)
        {
            card.BackColor = palette.SurfaceBg;
            foreach (Control c in card.Controls)
                c.ForeColor = Equals(c.Tag, "secondary") ? palette.TextSecondary : palette.TextPrimary;
        }
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }

    private static void RestartAsAdmin()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe)) return;
            Process.Start(new ProcessStartInfo { FileName = exe, UseShellExecute = true, Verb = "runas" });
            Application.Exit();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Elevation cancelled or failed: {ex.Message}", "Administrator Elevation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
