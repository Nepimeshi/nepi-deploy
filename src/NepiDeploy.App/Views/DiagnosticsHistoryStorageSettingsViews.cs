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
    private readonly DataGridView _grid;
    private readonly Label _lblWarn = new();

    public DiagnosticsBenchmarksView(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        _palette = palette;
        Dock = DockStyle.Fill;
        Padding = new Padding(18, 12, 18, 14);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 10) };
        _cmbSubcat.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbSubcat.Width = 175;
        _cmbSubcat.Items.AddRange(new object[] { "All Subcategories", "CPU", "GPU", "RAM", "Storage", "Motherboard", "Temperature monitoring", "General stability" });
        _cmbSubcat.SelectedIndex = 0;
        _cmbSubcat.SelectedIndexChanged += (_, _) => RefreshView();

        _numDurationMin.Minimum = 1;
        _numDurationMin.Maximum = 120;
        _numDurationMin.Value = 10;
        _numDurationMin.Width = 58;

        var btnLaunch = NativeUiHelpers.CreateStyledButton("Launch Selected Tool / Test", palette, primary: true, height: 32);
        btnLaunch.Click += async (_, _) => await LaunchSelectedAsync();
        var btnDownload = NativeUiHelpers.CreateStyledButton("Download Package", palette, height: 32);
        btnDownload.Click += (_, _) => DownloadSelected();
        var btnImport = NativeUiHelpers.CreateStyledButton("Import Local Tool", palette, height: 32);
        btnImport.Click += async (_, _) => await ImportSelectedAsync();

        var lCat = NativeUiHelpers.CreateLabel("Domain:", 9f); lCat.Padding = new Padding(0, 6, 4, 0);
        var lDur = NativeUiHelpers.CreateLabel("Duration (min):", 9f); lDur.Padding = new Padding(10, 6, 4, 0);
        bar.Controls.AddRange(new Control[] { lCat, _cmbSubcat, lDur, _numDurationMin, btnLaunch, btnDownload, btnImport });
        root.Controls.Add(bar, 0, 0);

        _grid = NativeUiHelpers.CreateModernGrid(palette);
        _grid.Columns.Add("tool", "Tool / Benchmark");
        _grid.Columns.Add("domain", "Domain");
        _grid.Columns.Add("type", "Delivery");
        _grid.Columns.Add("off", "Offline Status");
        _grid.Columns.Add("lic", "License");
        _grid.Columns.Add("desc", "Description");
        _grid.Columns["tool"]!.FillWeight = 20;
        _grid.Columns["domain"]!.FillWeight = 13;
        _grid.Columns["type"]!.FillWeight = 12;
        _grid.Columns["off"]!.FillWeight = 12;
        _grid.Columns["lic"]!.FillWeight = 15;
        _grid.Columns["desc"]!.FillWeight = 28;
        root.Controls.Add(_grid, 0, 1);

        _lblWarn.UseMnemonic = false;
        _lblWarn.Text = "Safety Policy: Stress tests NEVER run automatically during installation. Nepi Deploy never overclocks or alters voltages.";
        _lblWarn.AutoSize = true;
        _lblWarn.Padding = new Padding(0, 8, 0, 0);
        _lblWarn.Tag = "warning";
        root.Controls.Add(_lblWarn, 0, 2);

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
        _grid.Rows.Clear();
        foreach (var m in all.OrderBy(x => x.DiagnosticSubcategory).ThenBy(x => x.Name))
        {
            var copy = downloaded.FirstOrDefault(d => d.PackageId.Equals(m.Id, StringComparison.OrdinalIgnoreCase));
            int idx = _grid.Rows.Add(
                m.Name,
                m.DiagnosticSubcategory ?? m.Category.ToString(),
                m.PackageType.ToString(),
                copy != null ? $"Ready ({copy.Version})" : "Not Stored",
                PackageMetadataHelpers.LicenseBadgeText(m.License.Classification),
                m.Description
            );
            var row = _grid.Rows[idx];
            row.Tag = (m, copy);
            row.Cells["off"].Style.ForeColor = copy != null ? _palette.Success : _palette.TextSecondary;
        }
    }

    private async Task LaunchSelectedAsync()
    {
        if (_grid.SelectedRows.Count == 0) return;
        var (m, copy) = ((PackageManifest, DownloadedPackageRecord?))_grid.SelectedRows[0].Tag!;
        if (copy == null)
        {
            MessageBox.Show(this, $"{m.Name} is not stored offline yet. Download it in Mode A or click 'Import Local Tool'.", "Tool Missing Offline", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (m.IsStressTest || m.RequiresSafetyConfirmation)
        {
            var warningText =
                $"{m.SafetyWarningMessage}\n\nPlanned Test Duration: {_numDurationMin.Value} minute(s)\n" +
                "Safe-Stop Instructions: Keep HWiNFO64 / HWMonitor visible if available. Press ESC or click Stop inside the benchmark immediately if temperatures spike or artifacts appear.\n\nConfirm manual launch?";
            if (MessageBox.Show(this, warningText, $"Thermal & Stability Warning — {m.Name}", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
        }

        var res = await _svc.Executor.ExecuteAsync(m, copy, silent: false, createRestorePointForDrivers: false, safetyConfirmed: true);
        _svc.Reporting.RecordDiagnostic($"Manual Launch: {m.Name}", m.DiagnosticSubcategory ?? "Diagnostics", $"Duration target {_numDurationMin.Value} min — {res.Message}");
        if (res.Status is InstallStatus.Failed or InstallStatus.ManualActionRequired)
            MessageBox.Show(this, res.Message, m.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void DownloadSelected()
    {
        if (_grid.SelectedRows.Count == 0) return;
        var (m, _) = ((PackageManifest, DownloadedPackageRecord?))_grid.SelectedRows[0].Tag!;
        try
        {
            _svc.Downloads.EnqueueDownload(m, m.GetDefaultVariant(_svc.Settings.DefaultArchitecture), _svc.Settings.DefaultLanguage);
            MessageBox.Show(this, $"Queued {m.Name} for download.", "Download Queued", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Download Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private async Task ImportSelectedAsync()
    {
        if (_grid.SelectedRows.Count == 0) return;
        var (m, _) = ((PackageManifest, DownloadedPackageRecord?))_grid.SelectedRows[0].Tag!;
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
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}

public sealed class HistoryView : UserControl, IRefreshableView
{
    private readonly AppServices _svc;
    private ThemePalette _palette;
    private readonly DataGridView _gridInstalls;
    private readonly DataGridView _gridDiags;

    public HistoryView(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        _palette = palette;
        Dock = DockStyle.Fill;
        Padding = new Padding(18, 12, 18, 14);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 10) };
        var bHtml = NativeUiHelpers.CreateStyledButton("Export Install Report (HTML)", palette, primary: true, height: 32);
        bHtml.Click += (_, _) => Export("html");
        var bTxt = NativeUiHelpers.CreateStyledButton("Export TXT", palette, height: 32);
        bTxt.Click += (_, _) => Export("txt");
        var bCsv = NativeUiHelpers.CreateStyledButton("Export CSV", palette, height: 32);
        bCsv.Click += (_, _) => Export("csv");
        var bOpenReports = NativeUiHelpers.CreateStyledButton("Open Reports Folder", palette, height: 32);
        bOpenReports.Click += (_, _) => { try { Process.Start("explorer.exe", _svc.Storage.ReportsDirectory); } catch { } };
        bar.Controls.AddRange(new Control[] { bHtml, bTxt, bCsv, bOpenReports });
        root.Controls.Add(bar, 0, 0);

        var tabs = new TabControl { Dock = DockStyle.Fill };
        var tp1 = new TabPage("Installation History");
        _gridInstalls = NativeUiHelpers.CreateModernGrid(palette);
        _gridInstalls.Columns.Add("pc", "Computer");
        _gridInstalls.Columns.Add("app", "Application");
        _gridInstalls.Columns.Add("ver", "Version");
        _gridInstalls.Columns.Add("status", "Status");
        _gridInstalls.Columns.Add("time", "Completed");
        _gridInstalls.Columns.Add("res", "Result & Verification");
        _gridInstalls.Columns["pc"]!.FillWeight = 12;
        _gridInstalls.Columns["app"]!.FillWeight = 20;
        _gridInstalls.Columns["ver"]!.FillWeight = 10;
        _gridInstalls.Columns["status"]!.FillWeight = 15;
        _gridInstalls.Columns["time"]!.FillWeight = 13;
        _gridInstalls.Columns["res"]!.FillWeight = 30;
        tp1.Controls.Add(_gridInstalls);

        var tp2 = new TabPage("Diagnostic & Benchmark History");
        _gridDiags = NativeUiHelpers.CreateModernGrid(palette);
        _gridDiags.Columns.Add("pc", "Computer");
        _gridDiags.Columns.Add("act", "Action / Tool");
        _gridDiags.Columns.Add("cat", "Category");
        _gridDiags.Columns.Add("time", "Timestamp");
        _gridDiags.Columns.Add("notes", "Notes / Report");
        _gridDiags.Columns["pc"]!.FillWeight = 12;
        _gridDiags.Columns["act"]!.FillWeight = 22;
        _gridDiags.Columns["cat"]!.FillWeight = 14;
        _gridDiags.Columns["time"]!.FillWeight = 14;
        _gridDiags.Columns["notes"]!.FillWeight = 38;
        tp2.Controls.Add(_gridDiags);

        tabs.TabPages.AddRange(new[] { tp1, tp2 });
        root.Controls.Add(tabs, 0, 1);

        Controls.Add(root);
        ApplyTheme(palette);
    }

    public void RefreshView()
    {
        _gridInstalls.Rows.Clear();
        foreach (var e in _svc.Reporting.LoadInstallHistory(300))
            _gridInstalls.Rows.Add(e.MachineName, e.PackageName, e.Version, e.Status.ToString(), e.CompletedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), e.ResultMessage);

        _gridDiags.Rows.Clear();
        foreach (var d in _svc.Reporting.LoadDiagnosticHistory(300))
            _gridDiags.Rows.Add(d.MachineName, d.ToolOrAction, d.Category, d.TimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), d.Notes);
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
    private readonly DataGridView _gridPackages;

    public StorageManagerView(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        _palette = palette;
        Dock = DockStyle.Fill;
        Padding = new Padding(18, 12, 18, 14);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var infoCard = NativeUiHelpers.CreateCardPanel(palette, new Padding(14, 10, 14, 10));
        infoCard.Dock = DockStyle.Top;
        infoCard.Margin = new Padding(0, 0, 0, 10);
        _lblStorageInfo.UseMnemonic = false;
        _lblStorageInfo.AutoSize = true;
        infoCard.Controls.Add(_lblStorageInfo);
        root.Controls.Add(infoCard, 0, 0);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 2, 0, 10) };
        var btnExternal = NativeUiHelpers.CreateStyledButton("Select External Directory", palette, primary: true, height: 32);
        btnExternal.Click += (_, _) => ChooseExternalDir();
        var btnResetDefault = NativeUiHelpers.CreateStyledButton("Use Portable App Folder", palette, height: 32);
        btnResetDefault.Click += (_, _) => { _svc.Settings.CustomExternalPackageRoot = null; _svc.Storage.SetCustomPackageRoot(null); _svc.SaveSettings(); RefreshView(); };
        var btnCleanTemp = NativeUiHelpers.CreateStyledButton("Clean Temp (.part)", palette, height: 32);
        btnCleanTemp.Click += (_, _) => { var f = _svc.Storage.CleanTempDirectory(); MessageBox.Show(this, $"Freed {PackageMetadataHelpers.FormatBytes(f)} from Data/Temp.", "Temp Cleaned", MessageBoxButtons.OK, MessageBoxIcon.Information); RefreshView(); };
        var btnCleanCache = NativeUiHelpers.CreateStyledButton("Clean Cache", palette, height: 32);
        btnCleanCache.Click += (_, _) => { var f = _svc.Storage.CleanCacheDirectory(); MessageBox.Show(this, $"Freed {PackageMetadataHelpers.FormatBytes(f)} from Data/Cache.", "Cache Cleaned", MessageBoxButtons.OK, MessageBoxIcon.Information); RefreshView(); };
        var btnDelete = NativeUiHelpers.CreateStyledButton("Delete Selected Version", palette, danger: true, height: 32);
        btnDelete.Click += (_, _) => DeleteSelectedPackage();
        var btnOpenFolder = NativeUiHelpers.CreateStyledButton("Open Packages Folder", palette, height: 32);
        btnOpenFolder.Click += (_, _) => { try { Process.Start("explorer.exe", _svc.Storage.PackagesDirectory); } catch { } };
        bar.Controls.AddRange(new Control[] { btnExternal, btnResetDefault, btnCleanTemp, btnCleanCache, btnDelete, btnOpenFolder });
        root.Controls.Add(bar, 0, 1);

        _gridPackages = NativeUiHelpers.CreateModernGrid(palette);
        _gridPackages.Columns.Add("pkg", "Package");
        _gridPackages.Columns.Add("ver", "Version");
        _gridPackages.Columns.Add("arch", "Arch");
        _gridPackages.Columns.Add("size", "Size");
        _gridPackages.Columns.Add("sig", "Signature");
        _gridPackages.Columns.Add("sha", "SHA-256");
        _gridPackages.Columns.Add("path", "Portable Relative Path");
        _gridPackages.Columns["pkg"]!.FillWeight = 22;
        _gridPackages.Columns["ver"]!.FillWeight = 11;
        _gridPackages.Columns["arch"]!.FillWeight = 7;
        _gridPackages.Columns["size"]!.FillWeight = 9;
        _gridPackages.Columns["sig"]!.FillWeight = 13;
        _gridPackages.Columns["sha"]!.FillWeight = 13;
        _gridPackages.Columns["path"]!.FillWeight = 25;
        root.Controls.Add(_gridPackages, 0, 2);

        Controls.Add(root);
        ApplyTheme(palette);
    }

    public void RefreshView()
    {
        var h = _svc.Storage.GetHealthSnapshot(_svc.Settings.MinimumFreeSpaceMbWarning);
        _lblStorageInfo.Text =
            $"Active Library: {h.BaseDirectory}   |   Drive: {h.DriveRoot} ({h.DriveVolumeLabel}, {h.DriveTypeName})\n" +
            $"Free: {PackageMetadataHelpers.FormatBytes(h.AvailableFreeBytes)} / {PackageMetadataHelpers.FormatBytes(h.TotalDriveBytes)}   •   " +
            $"Packages: {PackageMetadataHelpers.FormatBytes(h.PackagesOccupiedBytes)}   •   Temp: {PackageMetadataHelpers.FormatBytes(h.TempOccupiedBytes)}   •   " +
            $"Cache: {PackageMetadataHelpers.FormatBytes(h.CacheOccupiedBytes)}   •   Logs/Reports: {PackageMetadataHelpers.FormatBytes(h.LogsAndReportsBytes)}";

        _gridPackages.Rows.Clear();
        foreach (var r in _svc.Storage.LoadDownloadedLibrary().OrderBy(x => x.Category).ThenBy(x => x.PackageName))
        {
            int idx = _gridPackages.Rows.Add(
                r.PackageName, r.Version, r.Architecture.ToString(), PackageMetadataHelpers.FormatBytes(r.FileSizeBytes),
                r.SignatureStatus.ToString(), string.IsNullOrEmpty(r.Sha256) ? "-" : r.Sha256[..Math.Min(16, r.Sha256.Length)] + "...", r.RelativePath);
            _gridPackages.Rows[idx].Tag = r;
        }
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
        if (_gridPackages.SelectedRows.Count == 0) return;
        var rec = (DownloadedPackageRecord)_gridPackages.SelectedRows[0].Tag!;
        if (MessageBox.Show(this, $"Explicitly delete offline package?\n\n{rec.PackageName} v{rec.Version}\nPath: {rec.RelativePath}", "Confirm Package Deletion", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        _svc.Storage.DeleteDownloadedPackageExplicit(rec.RecordId);
        RefreshView();
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}

public sealed class SettingsView : UserControl, IRefreshableView
{
    private readonly AppServices _svc;
    private readonly Action _onSettingsApplied;
    private ThemePalette _palette;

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
        Padding = new Padding(22, 16, 22, 16);
        AutoScroll = true;

        var card = NativeUiHelpers.CreateCardPanel(palette, new Padding(20));
        card.Dock = DockStyle.Top;
        card.AutoSize = true;

        var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, NativeUiHelpers.S(this, 270)));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, NativeUiHelpers.S(this, 360)));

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

        AddRow(grid, 0, "Interface Theme:", _cmbTheme);
        AddRow(grid, 1, "Default Architecture:", _cmbArch);
        AddRow(grid, 2, "Default Language:", _cmbLang);
        AddRow(grid, 3, "Resource / Memory Profile:", _cmbPerf);
        AddRow(grid, 4, "Max Simultaneous Downloads:", _numConc);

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

        int row = 5;
        foreach (var chk in new[] { _chkSha256, _chkSig, _chkLicWarn, _chkRestore, _chkPortable })
        {
            chk.UseMnemonic = false;
            chk.Padding = new Padding(0, 6, 0, 2);
            grid.Controls.Add(chk, 0, row);
            grid.SetColumnSpan(chk, 2);
            row++;
        }

        _lblRamSummary.UseMnemonic = false;
        _lblRamSummary.AutoSize = true;
        _lblRamSummary.Padding = new Padding(0, 12, 0, 12);
        _lblRamSummary.Tag = "secondary";
        grid.Controls.Add(_lblRamSummary, 0, row);
        grid.SetColumnSpan(_lblRamSummary, 2);
        row++;

        var btnFlow = new FlowLayoutPanel { AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        var btnSave = NativeUiHelpers.CreateStyledButton("Save & Apply Settings", palette, primary: true, height: 34);
        btnSave.Click += (_, _) => Save();
        var btnExportLogs = NativeUiHelpers.CreateStyledButton("Export Logs", palette, height: 34);
        btnExportLogs.Click += (_, _) => ExportLogs();
        var btnTrimRam = NativeUiHelpers.CreateStyledButton("Trim Working Memory", palette, height: 34);
        btnTrimRam.Click += (_, _) => { MemoryProfileManager.TrimMemory(compactLoh: true); RefreshView(); };
        var btnOpenRoot = NativeUiHelpers.CreateStyledButton("Open Portable Folder", palette, height: 34);
        btnOpenRoot.Click += (_, _) => { try { Process.Start("explorer.exe", _svc.Storage.AppRoot); } catch { } };
        var btnSupport = NativeUiHelpers.CreateStyledButton("Support / Donate", palette, height: 34);
        btnSupport.Click += (_, _) => { using var dlg = new Dialogs.SupportDialog(_palette); dlg.ShowDialog(this); };
        btnFlow.Controls.AddRange(new Control[] { btnSave, btnExportLogs, btnTrimRam, btnOpenRoot, btnSupport });

        grid.Controls.Add(btnFlow, 0, row);
        grid.SetColumnSpan(btnFlow, 2);

        card.Controls.Add(grid);
        Controls.Add(card);
        ApplyTheme(palette);
    }

    private static void AddRow(TableLayoutPanel grid, int row, string label, Control ctrl)
    {
        ctrl.Dock = DockStyle.Fill;
        var l = NativeUiHelpers.CreateLabel(label, 9.2f);
        l.Padding = new Padding(0, 6, 0, 6);
        grid.Controls.Add(l, 0, row);
        grid.Controls.Add(ctrl, 1, row);
    }

    public void RefreshView()
    {
        var s = _svc.Settings;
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
            $"Detected System RAM: {mem.TotalPhysicalGb:0.0} GB ({mem.AvailablePhysicalGb:0.0} GB available)  •  Profile: {mem.EffectiveProfile}\n" +
            $"Current Working Set: {PackageMetadataHelpers.FormatBytes(mem.ProcessWorkingSetBytes)}  •  Private Memory: {PackageMetadataHelpers.FormatBytes(mem.ProcessPrivateBytes)}";
    }

    private void Save()
    {
        var s = _svc.Settings;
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
        using var sfd = new SaveFileDialog { Title = "Export Nepi Deploy Logs", FileName = $"NepiDeploy_Logs_{DateTime.Now:yyyyMMdd_HHmmss}.txt", Filter = "Text Log (*.txt)|*.txt" };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;
        _svc.Logger.ExportLogsArchive(sfd.FileName);
        MessageBox.Show(this, $"Logs exported to:\n{sfd.FileName}", "Logs Exported", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}
