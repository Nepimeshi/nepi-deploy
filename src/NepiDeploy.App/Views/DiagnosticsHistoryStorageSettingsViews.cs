using System.Diagnostics;
using NepiDeploy.App.Theme;
using NepiDeploy.Core;
using NepiDeploy.Core.Models;
using NepiDeploy.Core.SystemInfo;

namespace NepiDeploy.App.Views;

public sealed class DiagnosticsBenchmarksView : UserControl, IRefreshableView
{
    private readonly AppServices _svc;
    private ThemePalette _palette;
    private readonly ComboBox _cmbSubcat = new();
    private readonly NumericUpDown _numDurationMin = new();
    private readonly DoubleBufferedListView _lv = new();
    private readonly Label _lblWarn = new();

    public DiagnosticsBenchmarksView(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        _palette = palette;
        Dock = DockStyle.Fill;
        Padding = new Padding(16);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var hdr = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        hdr.Controls.Add(new Label { Text = "Diagnostics & Benchmarks (Manual Technician Launch)", Font = new Font("Segoe UI", 15f, FontStyle.Bold), AutoSize = true });
        root.Controls.Add(hdr, 0, 0);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 8, 0, 8) };
        _cmbSubcat.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbSubcat.Width = 175;
        _cmbSubcat.Items.AddRange(new object[] { "All Subcategories", "CPU", "GPU", "RAM", "Storage", "Motherboard", "Temperature monitoring", "General stability" });
        _cmbSubcat.SelectedIndex = 0;
        _cmbSubcat.SelectedIndexChanged += (_, _) => RefreshView();

        _numDurationMin.Minimum = 1;
        _numDurationMin.Maximum = 120;
        _numDurationMin.Value = 10;
        _numDurationMin.Width = 60;

        var btnLaunch = NativeUiHelpers.CreateStyledButton("Launch Selected Tool / Test", palette, primary: true);
        btnLaunch.Click += async (_, _) => await LaunchSelectedAsync();

        var btnDownload = NativeUiHelpers.CreateStyledButton("Download (Mode A)", palette);
        btnDownload.Click += (_, _) => DownloadSelected();

        var btnImport = NativeUiHelpers.CreateStyledButton("Import Local Tool", palette);
        btnImport.Click += async (_, _) => await ImportSelectedAsync();

        bar.Controls.AddRange(new Control[]
        {
            new Label { Text = "Category:", AutoSize = true, Padding = new Padding(0, 6, 4, 0) },
            _cmbSubcat,
            new Label { Text = "Target Duration (min):", AutoSize = true, Padding = new Padding(10, 6, 4, 0) },
            _numDurationMin,
            btnLaunch, btnDownload, btnImport
        });
        root.Controls.Add(bar, 0, 1);

        _lv.Dock = DockStyle.Fill;
        _lv.Columns.Add("Tool / Benchmark", 215);
        _lv.Columns.Add("Domain", 130);
        _lv.Columns.Add("Delivery", 110);
        _lv.Columns.Add("Offline Status", 105);
        _lv.Columns.Add("License", 160);
        _lv.Columns.Add("Description", 350);
        root.Controls.Add(_lv, 0, 2);

        _lblWarn.Text = "Safety Policy: Stress tests NEVER run automatically during installation. Nepi Deploy never overclocks or alters CPU/GPU voltages. One passing benchmark does not guarantee fault-free hardware.";
        _lblWarn.AutoSize = true;
        _lblWarn.Padding = new Padding(0, 6, 0, 0);
        root.Controls.Add(_lblWarn, 0, 3);

        Controls.Add(root);
        ApplyTheme(palette);
    }

    public void RefreshView()
    {
        var all = _svc.Catalog.GetAll()
            .Where(m => m.Category is PackageCategory.HardwareMonitoring or PackageCategory.Benchmarks || !string.IsNullOrWhiteSpace(m.DiagnosticSubcategory));

        if (_cmbSubcat.SelectedIndex > 0)
        {
            var sub = _cmbSubcat.SelectedItem?.ToString();
            all = all.Where(m => string.Equals(m.DiagnosticSubcategory, sub, StringComparison.OrdinalIgnoreCase));
        }

        var downloaded = _svc.Storage.LoadDownloadedLibrary();
        _lv.BeginUpdate();
        _lv.Items.Clear();
        foreach (var m in all.OrderBy(x => x.DiagnosticSubcategory).ThenBy(x => x.Name))
        {
            var copy = downloaded.FirstOrDefault(d => d.PackageId.Equals(m.Id, StringComparison.OrdinalIgnoreCase));
            var lvi = new ListViewItem(m.Name) { Tag = (m, copy) };
            lvi.SubItems.Add(m.DiagnosticSubcategory ?? m.Category.ToString());
            lvi.SubItems.Add(m.PackageType.ToString());
            lvi.SubItems.Add(copy != null ? $"Ready ({copy.Version})" : "Not Stored");
            lvi.SubItems.Add(PackageMetadataHelpers.LicenseBadgeText(m.License.Classification));
            lvi.SubItems.Add(m.Description);
            lvi.ForeColor = copy != null ? _palette.Success : _palette.TextPrimary;
            _lv.Items.Add(lvi);
        }
        _lv.EndUpdate();
    }

    private async Task LaunchSelectedAsync()
    {
        if (_lv.SelectedItems.Count == 0) return;
        var (m, copy) = ((PackageManifest, DownloadedPackageRecord?))_lv.SelectedItems[0].Tag!;
        if (copy == null)
        {
            MessageBox.Show(this, $"{m.Name} is not stored offline yet. Download it in Mode A or click 'Import Local Tool'.", "Tool Missing Offline", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (m.IsStressTest || m.RequiresSafetyConfirmation)
        {
            var warningText =
                $"{m.SafetyWarningMessage}\n\n" +
                $"Planned Test Duration: {_numDurationMin.Value} minute(s)\n" +
                "Safe-Stop Instructions: Keep HWiNFO64 / HWMonitor visible if available. Press ESC or click Stop inside the benchmark tool immediately if CPU > 95°C, GPU hotspot > 100°C, or visual artifacts appear.\n\n" +
                "Confirm manual launch?";
            var confirm = MessageBox.Show(this, warningText, $"Thermal & Stability Warning — {m.Name}", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;
        }

        var res = await _svc.Executor.ExecuteAsync(m, copy, silent: false, createRestorePointForDrivers: false, safetyConfirmed: true);
        _svc.Reporting.RecordDiagnostic($"Manual Launch: {m.Name}", m.DiagnosticSubcategory ?? "Diagnostics",
            $"Duration target {_numDurationMin.Value} min — {res.Message}");
        if (res.Status == InstallStatus.Failed || res.Status == InstallStatus.ManualActionRequired)
            MessageBox.Show(this, res.Message, m.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void DownloadSelected()
    {
        if (_lv.SelectedItems.Count == 0) return;
        var (m, _) = ((PackageManifest, DownloadedPackageRecord?))_lv.SelectedItems[0].Tag!;
        try
        {
            _svc.Downloads.EnqueueDownload(m, m.GetDefaultVariant(_svc.Settings.DefaultArchitecture), _svc.Settings.DefaultLanguage);
            MessageBox.Show(this, $"Queued {m.Name} for download.", "Download Queued", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Download Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task ImportSelectedAsync()
    {
        if (_lv.SelectedItems.Count == 0) return;
        var (m, _) = ((PackageManifest, DownloadedPackageRecord?))_lv.SelectedItems[0].Tag!;
        using var ofd = new OpenFileDialog { Title = $"Import Local Package for {m.Name}", Filter = "All Supported|*.zip;*.exe;*.msi;*.iso|All Files|*.*" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        await _svc.Downloads.ImportLocalPackageAsync(m, m.GetDefaultVariant(), ofd.FileName, m.Version);
        RefreshView();
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        _lblWarn.ForeColor = palette.Warning;
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}

public sealed class HistoryView : UserControl, IRefreshableView
{
    private readonly AppServices _svc;
    private ThemePalette _palette;
    private readonly DoubleBufferedListView _lvInstalls = new();
    private readonly DoubleBufferedListView _lvDiags = new();

    public HistoryView(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        _palette = palette;
        Dock = DockStyle.Fill;
        Padding = new Padding(16);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 8) };
        bar.Controls.Add(new Label { Text = "Installation & Diagnostic History", Font = new Font("Segoe UI", 15f, FontStyle.Bold), AutoSize = true, Padding = new Padding(0, 0, 14, 0) });

        var bTxt = NativeUiHelpers.CreateStyledButton("Export Install Report (TXT)", palette);
        bTxt.Click += (_, _) => Export("txt");
        var bHtml = NativeUiHelpers.CreateStyledButton("Export Install Report (HTML)", palette, primary: true);
        bHtml.Click += (_, _) => Export("html");
        var bCsv = NativeUiHelpers.CreateStyledButton("Export Install Report (CSV)", palette);
        bCsv.Click += (_, _) => Export("csv");
        var bOpenReports = NativeUiHelpers.CreateStyledButton("Open Reports Folder", palette);
        bOpenReports.Click += (_, _) => { try { Process.Start("explorer.exe", _svc.Storage.ReportsDirectory); } catch { } };
        bar.Controls.AddRange(new Control[] { bTxt, bHtml, bCsv, bOpenReports });
        root.Controls.Add(bar, 0, 0);

        var tabs = new TabControl { Dock = DockStyle.Fill };
        var tp1 = new TabPage("Installation History");
        _lvInstalls.Dock = DockStyle.Fill;
        _lvInstalls.Columns.Add("Computer", 115);
        _lvInstalls.Columns.Add("Application", 200);
        _lvInstalls.Columns.Add("Version", 95);
        _lvInstalls.Columns.Add("Status", 145);
        _lvInstalls.Columns.Add("Completed", 130);
        _lvInstalls.Columns.Add("Result / Verification", 360);
        tp1.Controls.Add(_lvInstalls);

        var tp2 = new TabPage("Diagnostic & Benchmark History");
        _lvDiags.Dock = DockStyle.Fill;
        _lvDiags.Columns.Add("Computer", 115);
        _lvDiags.Columns.Add("Action / Tool", 220);
        _lvDiags.Columns.Add("Category", 130);
        _lvDiags.Columns.Add("Timestamp", 135);
        _lvDiags.Columns.Add("Notes / Report", 400);
        tp2.Controls.Add(_lvDiags);

        tabs.TabPages.AddRange(new[] { tp1, tp2 });
        root.Controls.Add(tabs, 0, 1);

        Controls.Add(root);
        ApplyTheme(palette);
    }

    public void RefreshView()
    {
        _lvInstalls.BeginUpdate();
        _lvInstalls.Items.Clear();
        foreach (var e in _svc.Reporting.LoadInstallHistory(300))
        {
            var lvi = new ListViewItem(e.MachineName);
            lvi.SubItems.Add(e.PackageName);
            lvi.SubItems.Add(e.Version);
            lvi.SubItems.Add(e.Status.ToString());
            lvi.SubItems.Add(e.CompletedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"));
            lvi.SubItems.Add(e.ResultMessage);
            _lvInstalls.Items.Add(lvi);
        }
        _lvInstalls.EndUpdate();

        _lvDiags.BeginUpdate();
        _lvDiags.Items.Clear();
        foreach (var d in _svc.Reporting.LoadDiagnosticHistory(300))
        {
            var lvi = new ListViewItem(d.MachineName);
            lvi.SubItems.Add(d.ToolOrAction);
            lvi.SubItems.Add(d.Category);
            lvi.SubItems.Add(d.TimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"));
            lvi.SubItems.Add(d.Notes);
            _lvDiags.Items.Add(lvi);
        }
        _lvDiags.EndUpdate();
    }

    private void Export(string fmt)
    {
        var entries = _svc.Reporting.LoadInstallHistory(500);
        var path = fmt switch
        {
            "html" => _svc.Reporting.ExportInstallationReportHtml(entries),
            "csv" => _svc.Reporting.ExportInstallationReportCsv(entries),
            _ => _svc.Reporting.ExportInstallationReportTxt(entries)
        };
        MessageBox.Show(this, $"Installation report saved:\n{path}", "Report Exported", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}

public sealed class StorageManagerView : UserControl, IRefreshableView
{
    private readonly AppServices _svc;
    private ThemePalette _palette;
    private readonly Label _lblStorageInfo = new();
    private readonly DoubleBufferedListView _lvPackages = new();

    public StorageManagerView(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        _palette = palette;
        Dock = DockStyle.Fill;
        Padding = new Padding(16);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var hdr = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        hdr.Controls.Add(new Label { Text = "Portable Storage Manager", Font = new Font("Segoe UI", 15f, FontStyle.Bold), AutoSize = true });
        _lblStorageInfo.AutoSize = true;
        _lblStorageInfo.Padding = new Padding(0, 6, 0, 6);
        hdr.Controls.Add(_lblStorageInfo);
        root.Controls.Add(hdr, 0, 0);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 4, 0, 8) };
        var btnExternal = NativeUiHelpers.CreateStyledButton("Select External Package Directory", palette, primary: true);
        btnExternal.Click += (_, _) => ChooseExternalDir();
        var btnResetDefault = NativeUiHelpers.CreateStyledButton("Use Portable App Folder", palette);
        btnResetDefault.Click += (_, _) =>
        {
            _svc.Settings.CustomExternalPackageRoot = null;
            _svc.Storage.SetCustomPackageRoot(null);
            _svc.SaveSettings();
            RefreshView();
        };
        var btnCleanTemp = NativeUiHelpers.CreateStyledButton("Clean Temp (.part)", palette);
        btnCleanTemp.Click += (_, _) =>
        {
            var freed = _svc.Storage.CleanTempDirectory();
            MessageBox.Show(this, $"Freed {PackageMetadataHelpers.FormatBytes(freed)} from Data/Temp.", "Temp Cleaned", MessageBoxButtons.OK, MessageBoxIcon.Information);
            RefreshView();
        };
        var btnCleanCache = NativeUiHelpers.CreateStyledButton("Clean Cache", palette);
        btnCleanCache.Click += (_, _) =>
        {
            var freed = _svc.Storage.CleanCacheDirectory();
            MessageBox.Show(this, $"Freed {PackageMetadataHelpers.FormatBytes(freed)} from Data/Cache.", "Cache Cleaned", MessageBoxButtons.OK, MessageBoxIcon.Information);
            RefreshView();
        };
        var btnDelete = NativeUiHelpers.CreateStyledButton("Delete Selected Package Version", palette, danger: true);
        btnDelete.Click += (_, _) => DeleteSelectedPackage();
        var btnOpenFolder = NativeUiHelpers.CreateStyledButton("Open Packages Folder", palette);
        btnOpenFolder.Click += (_, _) => { try { Process.Start("explorer.exe", _svc.Storage.PackagesDirectory); } catch { } };

        bar.Controls.AddRange(new Control[] { btnExternal, btnResetDefault, btnCleanTemp, btnCleanCache, btnDelete, btnOpenFolder });
        root.Controls.Add(bar, 0, 1);

        _lvPackages.Dock = DockStyle.Fill;
        _lvPackages.Columns.Add("Package", 210);
        _lvPackages.Columns.Add("Version", 105);
        _lvPackages.Columns.Add("Arch", 65);
        _lvPackages.Columns.Add("Size", 90);
        _lvPackages.Columns.Add("Signature", 120);
        _lvPackages.Columns.Add("SHA-256 (prefix)", 135);
        _lvPackages.Columns.Add("Portable Relative Path", 340);
        root.Controls.Add(_lvPackages, 0, 2);

        Controls.Add(root);
        ApplyTheme(palette);
    }

    public void RefreshView()
    {
        var h = _svc.Storage.GetHealthSnapshot(_svc.Settings.MinimumFreeSpaceMbWarning);
        _lblStorageInfo.Text =
            $"Active Root: {h.BaseDirectory}  |  Drive: {h.DriveRoot} ({h.DriveVolumeLabel}, {h.DriveTypeName})\n" +
            $"Free: {PackageMetadataHelpers.FormatBytes(h.AvailableFreeBytes)} / {PackageMetadataHelpers.FormatBytes(h.TotalDriveBytes)}  |  " +
            $"Packages: {PackageMetadataHelpers.FormatBytes(h.PackagesOccupiedBytes)}  |  Temp: {PackageMetadataHelpers.FormatBytes(h.TempOccupiedBytes)}  |  " +
            $"Cache: {PackageMetadataHelpers.FormatBytes(h.CacheOccupiedBytes)}  |  Logs & Reports: {PackageMetadataHelpers.FormatBytes(h.LogsAndReportsBytes)}";

        _lvPackages.BeginUpdate();
        _lvPackages.Items.Clear();
        foreach (var r in _svc.Storage.LoadDownloadedLibrary().OrderBy(x => x.Category).ThenBy(x => x.PackageName))
        {
            var lvi = new ListViewItem(r.PackageName) { Tag = r };
            lvi.SubItems.Add(r.Version);
            lvi.SubItems.Add(r.Architecture.ToString());
            lvi.SubItems.Add(PackageMetadataHelpers.FormatBytes(r.FileSizeBytes));
            lvi.SubItems.Add(r.SignatureStatus.ToString());
            lvi.SubItems.Add(string.IsNullOrEmpty(r.Sha256) ? "-" : r.Sha256[..Math.Min(16, r.Sha256.Length)] + "...");
            lvi.SubItems.Add(r.RelativePath);
            _lvPackages.Items.Add(lvi);
        }
        _lvPackages.EndUpdate();
    }

    private void ChooseExternalDir()
    {
        using var fbd = new FolderBrowserDialog { Description = "Select external USB/HDD/SSD directory for Nepi Deploy offline packages" };
        if (fbd.ShowDialog(this) != DialogResult.OK) return;
        _svc.Storage.SetCustomPackageRoot(fbd.SelectedPath);
        _svc.Settings.CustomExternalPackageRoot = fbd.SelectedPath;
        _svc.SaveSettings();
        RefreshView();
    }

    private void DeleteSelectedPackage()
    {
        if (_lvPackages.SelectedItems.Count == 0) return;
        var rec = (DownloadedPackageRecord)_lvPackages.SelectedItems[0].Tag!;
        var confirm = MessageBox.Show(this,
            $"Explicitly delete offline package?\n\n{rec.PackageName} v{rec.Version}\nPath: {rec.RelativePath}\nSize: {PackageMetadataHelpers.FormatBytes(rec.FileSizeBytes)}",
            "Confirm Explicit Package Deletion", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;
        _svc.Storage.DeleteDownloadedPackageExplicit(rec.RecordId);
        RefreshView();
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        _lblStorageInfo.ForeColor = palette.TextSecondary;
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}

public sealed class SettingsView : UserControl, IRefreshableView
{
    private readonly AppServices _svc;
    private readonly Action _onSettingsApplied;
    private ThemePalette _palette;

    private readonly ComboBox _cmbMode = new();
    private readonly ComboBox _cmbTheme = new();
    private readonly ComboBox _cmbArch = new();
    private readonly ComboBox _cmbLang = new();
    private readonly ComboBox _cmbPerf = new();
    private readonly NumericUpDown _numConc = new();
    private readonly CheckBox _chkSha256 = new();
    private readonly CheckBox _chkSig = new();
    private readonly CheckBox _chkLicWarn = new();
    private readonly CheckBox _chkRestore = new();
    private readonly CheckBox _chkPortable = new();
    private readonly Label _lblRamSummary = new();

    public SettingsView(AppServices svc, ThemePalette palette, Action onSettingsApplied)
    {
        _svc = svc;
        _palette = palette;
        _onSettingsApplied = onSettingsApplied;
        Dock = DockStyle.Fill;
        Padding = new Padding(20);
        AutoScroll = true;

        var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 320));

        var title = new Label { Text = "Settings & Performance Profile", Font = new Font("Segoe UI", 15f, FontStyle.Bold), AutoSize = true, Padding = new Padding(0, 0, 0, 12) };
        grid.Controls.Add(title, 0, 0);
        grid.SetColumnSpan(title, 2);

        _cmbMode.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbMode.Items.AddRange(new object[] { "Mode A — Prepare & Download (Online)", "Mode B — Offline Technician (No Network)" });
        _cmbTheme.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbTheme.Items.AddRange(new object[] { "Dark Theme", "Light Theme" });
        _cmbArch.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbArch.Items.AddRange(new object[] { "X64", "X86", "Arm64" });
        _cmbLang.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbLang.Items.AddRange(new object[] { "en-US", "es-ES", "fr-FR", "de-DE", "pt-BR", "ar-SA", "tr-TR", "ja-JP", "zh-CN" });
        _cmbPerf.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbPerf.Items.AddRange(new object[] { "Auto (Inspect System RAM)", "LowMemory (<= 4 GB RAM)", "Balanced (8 GB RAM)", "Performance (> 8 GB RAM)" });
        _numConc.Minimum = 1;
        _numConc.Maximum = 6;

        AddRow(grid, 1, "Operating Mode:", _cmbMode);
        AddRow(grid, 2, "Interface Theme:", _cmbTheme);
        AddRow(grid, 3, "Default Architecture:", _cmbArch);
        AddRow(grid, 4, "Default Language:", _cmbLang);
        AddRow(grid, 5, "Resource / Memory Profile:", _cmbPerf);
        AddRow(grid, 6, "Max Simultaneous Downloads:", _numConc);

        _chkSha256.Text = "Verify SHA-256 checksums when authoritative hashes exist";
        _chkSha256.AutoSize = true;
        _chkSig.Text = "Verify Authenticode digital signatures (WinVerifyTrust)";
        _chkSig.AutoSize = true;
        _chkLicWarn.Text = "Display commercial-use licensing warnings before running restricted tools";
        _chkLicWarn.AutoSize = true;
        _chkRestore.Text = "Attempt Windows System Restore Point before graphics driver installs";
        _chkRestore.AutoSize = true;
        _chkPortable.Text = "Portable Mode (keep all settings, manifests, logs, reports inside app directory)";
        _chkPortable.AutoSize = true;

        int row = 7;
        foreach (var chk in new[] { _chkSha256, _chkSig, _chkLicWarn, _chkRestore, _chkPortable })
        {
            chk.Padding = new Padding(0, 6, 0, 2);
            grid.Controls.Add(chk, 0, row);
            grid.SetColumnSpan(chk, 2);
            row++;
        }

        _lblRamSummary.AutoSize = true;
        _lblRamSummary.Padding = new Padding(0, 12, 0, 12);
        grid.Controls.Add(_lblRamSummary, 0, row);
        grid.SetColumnSpan(_lblRamSummary, 2);
        row++;

        var btnFlow = new FlowLayoutPanel { AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        var btnSave = NativeUiHelpers.CreateStyledButton("Save & Apply Settings", palette, primary: true);
        btnSave.Click += (_, _) => Save();
        var btnExportLogs = NativeUiHelpers.CreateStyledButton("Export Logs", palette);
        btnExportLogs.Click += (_, _) => ExportLogs();
        var btnTrimRam = NativeUiHelpers.CreateStyledButton("Trim Working Memory Now", palette);
        btnTrimRam.Click += (_, _) => { MemoryProfileManager.TrimMemory(compactLoh: true); RefreshView(); };
        var btnOpenRoot = NativeUiHelpers.CreateStyledButton("Open Portable Root Folder", palette);
        btnOpenRoot.Click += (_, _) => { try { Process.Start("explorer.exe", _svc.Storage.AppRoot); } catch { } };
        var btnSupport = NativeUiHelpers.CreateStyledButton("Support / Donate", palette);
        btnSupport.Click += (_, _) => { using var dlg = new Dialogs.SupportDialog(_palette); dlg.ShowDialog(this); };
        btnFlow.Controls.AddRange(new Control[] { btnSave, btnExportLogs, btnTrimRam, btnOpenRoot, btnSupport });

        grid.Controls.Add(btnFlow, 0, row);
        grid.SetColumnSpan(btnFlow, 2);

        Controls.Add(grid);
        ApplyTheme(palette);
    }

    private static void AddRow(TableLayoutPanel grid, int row, string label, Control ctrl)
    {
        ctrl.Dock = DockStyle.Fill;
        grid.Controls.Add(new Label { Text = label, AutoSize = true, Padding = new Padding(0, 6, 0, 6) }, 0, row);
        grid.Controls.Add(ctrl, 1, row);
    }

    public void RefreshView()
    {
        var s = _svc.Settings;
        _cmbMode.SelectedIndex = s.Mode == OperatingMode.OfflineTechnician ? 1 : 0;
        _cmbTheme.SelectedIndex = s.Theme == AppTheme.Light ? 1 : 0;
        _cmbArch.SelectedItem = s.DefaultArchitecture.ToString();
        _cmbLang.SelectedItem = s.DefaultLanguage;
        _cmbPerf.SelectedIndex = (int)s.PerformanceProfile;
        _numConc.Value = Math.Clamp(s.MaxConcurrentDownloads, 1, 6);
        _chkSha256.Checked = s.VerifySha256WhenAvailable;
        _chkSig.Checked = s.VerifyAuthenticodeSignatures;
        _chkLicWarn.Checked = s.WarnOnCommercialLicenseRestrictions;
        _chkRestore.Checked = s.CreateRestorePointBeforeDriverInstall;
        _chkPortable.Checked = s.PortableModeEnabled;

        var mem = MemoryProfileManager.Evaluate(s.PerformanceProfile);
        _lblRamSummary.Text =
            $"Detected System RAM: {mem.TotalPhysicalGb:0.0} GB ({mem.AvailablePhysicalGb:0.0} GB available)  |  " +
            $"Detected Profile: {mem.DetectedProfile}  |  Effective: {mem.EffectiveProfile}\n" +
            $"Nepi Deploy Current Working Set: {PackageMetadataHelpers.FormatBytes(mem.ProcessWorkingSetBytes)}  |  " +
            $"Private Memory: {PackageMetadataHelpers.FormatBytes(mem.ProcessPrivateBytes)}";
    }

    private void Save()
    {
        var s = _svc.Settings;
        s.Mode = _cmbMode.SelectedIndex == 1 ? OperatingMode.OfflineTechnician : OperatingMode.PrepareAndDownload;
        s.Theme = _cmbTheme.SelectedIndex == 1 ? AppTheme.Light : AppTheme.Dark;
        if (Enum.TryParse<ArchitectureType>(_cmbArch.SelectedItem?.ToString(), out var arch)) s.DefaultArchitecture = arch;
        s.DefaultLanguage = _cmbLang.SelectedItem?.ToString() ?? "en-US";
        s.PerformanceProfile = (PerformanceProfile)_cmbPerf.SelectedIndex;
        s.MaxConcurrentDownloads = (int)_numConc.Value;

        if (s.PerformanceProfile == PerformanceProfile.Auto)
        {
            var eval = MemoryProfileManager.Evaluate(PerformanceProfile.Auto);
            s.MaxConcurrentDownloads = Math.Min(s.MaxConcurrentDownloads, eval.RecommendedMaxConcurrentDownloads);
        }

        s.VerifySha256WhenAvailable = _chkSha256.Checked;
        s.VerifyAuthenticodeSignatures = _chkSig.Checked;
        s.WarnOnCommercialLicenseRestrictions = _chkLicWarn.Checked;
        s.CreateRestorePointBeforeDriverInstall = _chkRestore.Checked;
        s.PortableModeEnabled = _chkPortable.Checked;

        _svc.SaveSettings();
        _onSettingsApplied();
        RefreshView();
        MessageBox.Show(this, "Settings saved to portable Settings/settings.json.", "Settings Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ExportLogs()
    {
        using var sfd = new SaveFileDialog
        {
            Title = "Export Nepi Deploy Logs",
            FileName = $"NepiDeploy_Logs_{DateTime.Now:yyyyMMdd_HHmmss}.txt",
            Filter = "Text Log (*.txt)|*.txt"
        };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;
        _svc.Logger.ExportLogsArchive(sfd.FileName);
        MessageBox.Show(this, $"Logs exported to:\n{sfd.FileName}", "Logs Exported", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        _lblRamSummary.ForeColor = palette.TextSecondary;
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}
