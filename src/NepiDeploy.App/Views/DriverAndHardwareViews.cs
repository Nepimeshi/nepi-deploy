using System.Diagnostics;
using NepiDeploy.App.Theme;
using NepiDeploy.Core;
using NepiDeploy.Core.Models;
using NepiDeploy.Hardware;

namespace NepiDeploy.App.Views;

public sealed class DriverManagerView : UserControl, IRefreshableView
{
    private readonly AppServices _svc;
    private ThemePalette _palette;
    private readonly DoubleBufferedListView _lvGpus = new();
    private readonly DoubleBufferedListView _lvDrivers = new();
    private readonly Label _lblStatus = new();

    public DriverManagerView(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        _palette = palette;
        Dock = DockStyle.Fill;
        Padding = new Padding(16);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var hdr = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        hdr.Controls.Add(new Label { Text = "Graphics Driver Manager (NVIDIA / AMD / Intel)", Font = new Font("Segoe UI", 15f, FontStyle.Bold), AutoSize = true, Padding = new Padding(0, 0, 14, 0) });
        var btnScan = NativeUiHelpers.CreateStyledButton("Detect GPUs", palette, primary: true);
        btnScan.Click += async (_, _) => await DetectGpusAsync();
        var btnRestore = NativeUiHelpers.CreateStyledButton("Create Restore Point", palette);
        btnRestore.Click += (_, _) =>
        {
            var r = HardwareDetectionService.TryCreateSystemRestorePoint("Nepi Deploy Manual Driver Checkpoint");
            MessageBox.Show(this, r.Message, "System Restore Point", MessageBoxButtons.OK, r.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        };
        var btnDdu = NativeUiHelpers.CreateStyledButton("Launch DDU (Advanced Safe Mode Tool)", palette, danger: true);
        btnDdu.Click += async (_, _) => await LaunchDduWithWarningAsync();
        hdr.Controls.AddRange(new Control[] { btnScan, btnRestore, btnDdu });
        root.Controls.Add(hdr, 0, 0);

        _lvGpus.Dock = DockStyle.Fill;
        _lvGpus.Columns.Add("Vendor", 95);
        _lvGpus.Columns.Add("Detected GPU Model", 270);
        _lvGpus.Columns.Add("VRAM", 95);
        _lvGpus.Columns.Add("Current Driver Version", 145);
        _lvGpus.Columns.Add("Driver Date", 105);
        _lvGpus.Columns.Add("Hardware ID (PCI)", 320);
        root.Controls.Add(_lvGpus, 0, 1);

        var drvBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 10, 0, 6) };
        drvBar.Controls.Add(new Label { Text = "Driver Packages & Compatibility", Font = new Font("Segoe UI", 11f, FontStyle.Bold), AutoSize = true, Padding = new Padding(0, 6, 14, 0) });
        var btnInstallDrv = NativeUiHelpers.CreateStyledButton("Verify & Install Selected Driver", palette, primary: true);
        btnInstallDrv.Click += async (_, _) => await InstallSelectedDriverAsync();
        var btnImportDrv = NativeUiHelpers.CreateStyledButton("Import Official Offline Driver", palette);
        btnImportDrv.Click += async (_, _) => await ImportDriverAsync();
        var btnVendorSite = NativeUiHelpers.CreateStyledButton("Open Official Vendor Download Page", palette);
        btnVendorSite.Click += (_, _) => OpenSelectedVendorPage();
        drvBar.Controls.AddRange(new Control[] { btnInstallDrv, btnImportDrv, btnVendorSite });
        root.Controls.Add(drvBar, 0, 2);

        _lvDrivers.Dock = DockStyle.Fill;
        _lvDrivers.Columns.Add("Driver Package", 250);
        _lvDrivers.Columns.Add("Vendor", 85);
        _lvDrivers.Columns.Add("Offline Status", 130);
        _lvDrivers.Columns.Add("Hardware Compatibility", 260);
        _lvDrivers.Columns.Add("Signature", 160);
        root.Controls.Add(_lvDrivers, 0, 3);

        _lblStatus.Text = "Safety Rule: Nepi Deploy blocks incompatible graphics drivers and never removes existing drivers automatically.";
        _lblStatus.AutoSize = true;
        _lblStatus.Padding = new Padding(0, 6, 0, 0);
        root.Controls.Add(_lblStatus, 0, 4);

        Controls.Add(root);
        ApplyTheme(palette);
    }

    public void RefreshView()
    {
        if (_svc.LastHardwareSnapshot == null)
        {
            _ = DetectGpusAsync();
        }
        else
        {
            PopulateLists(_svc.LastHardwareSnapshot);
        }
    }

    private async Task DetectGpusAsync()
    {
        _lblStatus.Text = "Scanning Windows graphics adapters and driver versions...";
        var snap = await _svc.Hardware.CollectAsync();
        _svc.LastHardwareSnapshot = snap;
        PopulateLists(snap);
        _lblStatus.Text = $"Detected {snap.Gpus.Count} graphics adapter(s).";
    }

    private void PopulateLists(HardwareSnapshot snap)
    {
        _lvGpus.BeginUpdate();
        _lvGpus.Items.Clear();
        foreach (var g in snap.Gpus)
        {
            var lvi = new ListViewItem(g.Vendor.ToString());
            lvi.SubItems.Add(g.Model);
            lvi.SubItems.Add(PackageMetadataHelpers.FormatBytes(g.VramBytes));
            lvi.SubItems.Add(g.DriverVersion);
            lvi.SubItems.Add(g.DriverDate);
            lvi.SubItems.Add(g.HardwareId);
            _lvGpus.Items.Add(lvi);
        }
        _lvGpus.EndUpdate();

        var downloaded = _svc.Storage.LoadDownloadedLibrary();
        var driverManifests = _svc.Catalog.Query(new Catalog.CatalogQuery { Category = PackageCategory.GPUDrivers, Limit = 0 });

        _lvDrivers.BeginUpdate();
        _lvDrivers.Items.Clear();
        foreach (var m in driverManifests)
        {
            var copies = downloaded.Where(d => d.PackageId.Equals(m.Id, StringComparison.OrdinalIgnoreCase)).ToList();
            var compat = _svc.Hardware.AssessDriverCompatibility(m, ArchitectureType.X64, snap);
            var lvi = new ListViewItem(m.Name) { Tag = (m, copies.FirstOrDefault(), compat) };
            lvi.SubItems.Add(m.DriverGpuVendor?.ToString() ?? "Any");
            lvi.SubItems.Add(copies.Count > 0 ? $"Ready ({copies.Count} ver)" : "Not Downloaded");
            lvi.SubItems.Add(compat.IsCompatible ? $"COMPATIBLE — {compat.MatchedGpu?.Model}" : $"MISMATCH — {compat.Summary}");
            lvi.SubItems.Add(copies.FirstOrDefault()?.SignatureStatus.ToString() ?? "N/A");
            lvi.ForeColor = !compat.IsCompatible ? _palette.Danger : (copies.Count > 0 ? _palette.Success : _palette.TextPrimary);
            _lvDrivers.Items.Add(lvi);
        }
        _lvDrivers.EndUpdate();
    }

    private async Task InstallSelectedDriverAsync()
    {
        if (_lvDrivers.SelectedItems.Count == 0) return;
        var (manifest, record, compat) = ((PackageManifest, DownloadedPackageRecord?, DriverCompatibilityAssessment))_lvDrivers.SelectedItems[0].Tag!;
        if (record == null)
        {
            MessageBox.Show(this, "This driver package is not yet stored offline. Download the official package from the vendor and click 'Import Official Offline Driver'.", "Driver Not Offline", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (!compat.IsCompatible)
        {
            MessageBox.Show(this, $"INSTALLATION BLOCKED:\n\n{compat.Summary}\n\nNepi Deploy refuses to install an incompatible graphics driver.", "Hardware Mismatch Blocked", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var confirm = MessageBox.Show(this,
            $"Confirm Graphics Driver Installation:\n\n" +
            $"Package: {manifest.Name} (v{record.Version})\n" +
            $"Target GPU: {compat.MatchedGpu?.Model}\n" +
            $"Current Driver: {compat.MatchedGpu?.DriverVersion}\n" +
            $"Signature: {record.SignatureStatus} ({record.SignerSubject ?? "Unverified"})\n\n" +
            "Warning: Screen flickering or brief display blackout may occur.\n" +
            (_svc.Settings.CreateRestorePointBeforeDriverInstall ? "A Windows System Restore Point will be attempted first (does not guarantee recovery).\n\n" : "\n") +
            "Proceed with controlled driver installation?",
            "Confirm Graphics Driver Install", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;

        var res = await _svc.Executor.ExecuteAsync(manifest, record, silent: false, createRestorePointForDrivers: _svc.Settings.CreateRestorePointBeforeDriverInstall, safetyConfirmed: true);
        MessageBox.Show(this, $"{res.Status}\n\n{res.Message}", "Driver Installation Result", MessageBoxButtons.OK,
            res.Status == InstallStatus.Failed ? MessageBoxIcon.Error : MessageBoxIcon.Information);
        await DetectGpusAsync();
    }

    private async Task ImportDriverAsync()
    {
        if (_lvDrivers.SelectedItems.Count == 0)
        {
            MessageBox.Show(this, "Select a GPU driver entry (NVIDIA, AMD, or Intel) first.", "Select Driver Entry", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var (manifest, _, _) = ((PackageManifest, DownloadedPackageRecord?, DriverCompatibilityAssessment))_lvDrivers.SelectedItems[0].Tag!;
        using var ofd = new OpenFileDialog { Title = $"Import Official Offline Driver for {manifest.Name}", Filter = "Driver Packages (*.exe;*.zip)|*.exe;*.zip|All Files|*.*" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;

        var rec = await _svc.Downloads.ImportLocalPackageAsync(manifest, manifest.GetDefaultVariant(), ofd.FileName, Path.GetFileNameWithoutExtension(ofd.FileName));
        MessageBox.Show(this, $"Imported {rec.FileName}\nSignature: {rec.SignatureStatus} ({rec.SignerSubject ?? "N/A"})\nSHA-256: {rec.Sha256}", "Driver Imported", MessageBoxButtons.OK, MessageBoxIcon.Information);
        RefreshView();
    }

    private void OpenSelectedVendorPage()
    {
        if (_lvDrivers.SelectedItems.Count == 0) return;
        var (manifest, _, _) = ((PackageManifest, DownloadedPackageRecord?, DriverCompatibilityAssessment))_lvDrivers.SelectedItems[0].Tag!;
        if (!string.IsNullOrWhiteSpace(manifest.Source.OfficialPageUrl))
            try { Process.Start(new ProcessStartInfo { FileName = manifest.Source.OfficialPageUrl, UseShellExecute = true }); } catch { }
    }

    private async Task LaunchDduWithWarningAsync()
    {
        var ddu = _svc.Catalog.GetById("ddu");
        if (ddu == null) return;
        var warn = MessageBox.Show(this, ddu.SafetyWarningMessage, "DDU — Advanced Graphics Driver Cleanup Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (warn != DialogResult.Yes) return;

        var rec = _svc.Storage.LoadDownloadedLibrary().FirstOrDefault(r => r.PackageId == "ddu");
        if (rec == null)
        {
            MessageBox.Show(this, "DDU package is not yet stored offline. Download official DDU from wagnardsoft.com and import it via the Software Catalog.", "DDU Not Stored Offline", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var res = await _svc.Executor.ExecuteAsync(ddu, rec, silent: false, createRestorePointForDrivers: false, safetyConfirmed: true);
        _svc.Reporting.RecordDiagnostic("Launched DDU (Manual)", "GPU Cleanup", res.Message);
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        _lblStatus.ForeColor = palette.TextSecondary;
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}

public sealed class HardwareInfoView : UserControl, IRefreshableView
{
    private readonly AppServices _svc;
    private ThemePalette _palette;
    private readonly RichTextBox _rtbSummary = new();
    private readonly Label _lblStatus = new();

    public HardwareInfoView(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        _palette = palette;
        Dock = DockStyle.Fill;
        Padding = new Padding(16);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 10) };
        bar.Controls.Add(new Label { Text = "Hardware Information & Diagnostics", Font = new Font("Segoe UI", 15f, FontStyle.Bold), AutoSize = true, Padding = new Padding(0, 0, 16, 0) });

        var btnCollect = NativeUiHelpers.CreateStyledButton("Collect Hardware Info", palette, primary: true);
        btnCollect.Click += async (_, _) => await CollectAsync();
        var btnHtml = NativeUiHelpers.CreateStyledButton("Export HTML Report", palette);
        btnHtml.Click += (_, _) => ExportReport(html: true);
        var btnTxt = NativeUiHelpers.CreateStyledButton("Export TXT Report", palette);
        btnTxt.Click += (_, _) => ExportReport(html: false);
        bar.Controls.AddRange(new Control[] { btnCollect, btnHtml, btnTxt });
        root.Controls.Add(bar, 0, 0);

        _rtbSummary.Dock = DockStyle.Fill;
        _rtbSummary.ReadOnly = true;
        _rtbSummary.Font = new Font("Consolas", 9.5f);
        _rtbSummary.BorderStyle = BorderStyle.FixedSingle;
        root.Controls.Add(_rtbSummary, 0, 1);

        _lblStatus.AutoSize = true;
        _lblStatus.Padding = new Padding(0, 6, 0, 0);
        _lblStatus.Text = "Click 'Collect Hardware Info' to inspect CPU, GPU, RAM, Motherboard, BIOS, Storage/SMART, and Windows OS.";
        root.Controls.Add(_lblStatus, 0, 2);

        Controls.Add(root);
        ApplyTheme(palette);
    }

    public void RefreshView()
    {
        if (_svc.LastHardwareSnapshot == null)
            _ = CollectAsync();
        else
            RenderSnapshot(_svc.LastHardwareSnapshot);
    }

    private async Task CollectAsync()
    {
        _lblStatus.Text = "Collecting live hardware data from Windows WMI/Win32...";
        var snap = await _svc.Hardware.CollectAsync();
        _svc.LastHardwareSnapshot = snap;
        RenderSnapshot(snap);
        _lblStatus.Text = $"Hardware snapshot updated at {snap.CollectedAtUtc.ToLocalTime():HH:mm:ss}.";
    }

    private void RenderSnapshot(HardwareSnapshot hw)
    {
        var lines = new List<string>
        {
            $"NEPI DEPLOY — LIVE HARDWARE SUMMARY ({hw.Os.ComputerName})",
            new string('=', 74),
            "",
            "[1] OPERATING SYSTEM (Windows WMI / Licensing)",
            $"  Edition:      {hw.Os.Edition}",
            $"  Version:      {hw.Os.Version} (Build {hw.Os.BuildNumber})",
            $"  Architecture: {hw.Os.Architecture}",
            $"  Activation:   {hw.Os.ActivationStatus}",
            "",
            "[2] PROCESSOR (CPU)",
            $"  Model:        {hw.Cpu.Model}",
            $"  Manufacturer: {hw.Cpu.Manufacturer}",
            $"  Cores/Threads:{hw.Cpu.Cores} Cores / {hw.Cpu.Threads} Threads ({hw.Cpu.Architecture})",
            $"  Clock Speed:  Current {hw.Cpu.CurrentClockMhz} MHz / Max {hw.Cpu.MaxClockMhz} MHz",
            "",
            "[3] MOTHERBOARD & BIOS",
            $"  Board:        {hw.Motherboard.Manufacturer} {hw.Motherboard.Model}",
            $"  BIOS:         {hw.Motherboard.BiosManufacturer} — {hw.Motherboard.BiosVersion} ({hw.Motherboard.BiosReleaseDate})",
            "",
            "[4] MEMORY (RAM)",
            $"  Total RAM:    {PackageMetadataHelpers.FormatBytes(hw.Ram.TotalPhysicalBytes)} (Available: {PackageMetadataHelpers.FormatBytes(hw.Ram.AvailablePhysicalBytes)})",
            $"  Memory Type:  {hw.Ram.PrimaryMemoryType}"
        };
        foreach (var m in hw.Ram.Modules)
            lines.Add($"  DIMM {m.Slot}: {PackageMetadataHelpers.FormatBytes(m.CapacityBytes)} {m.MemoryType} @ {m.SpeedMhz} MHz ({m.Manufacturer} {m.PartNumber})");

        lines.Add("");
        lines.Add("[5] GRAPHICS ADAPTERS (GPU)");
        foreach (var g in hw.Gpus)
        {
            lines.Add($"  [{g.Vendor}] {g.Model}");
            lines.Add($"    VRAM: {PackageMetadataHelpers.FormatBytes(g.VramBytes)} | Driver: {g.DriverVersion} ({g.DriverDate})");
            lines.Add($"    HWID: {g.HardwareId}");
        }

        lines.Add("");
        lines.Add("[6] STORAGE & SMART HEALTH");
        foreach (var d in hw.StorageDrives)
            lines.Add($"  {d.Model} | {PackageMetadataHelpers.FormatBytes(d.CapacityBytes)} | {d.DriveType} ({d.InterfaceType}) | Health: {d.HealthStatus} | {d.SmartSummary}");

        lines.Add("");
        lines.Add("[7] ITEMS THAT COULD NOT BE DETECTED DIRECTLY FROM WINDOWS");
        if (hw.UndetectableItems.Count == 0) lines.Add("  None — all queried Windows WMI classes responded.");
        else foreach (var u in hw.UndetectableItems) lines.Add($"  - {u}");

        lines.Add("");
        lines.Add($"NOTE: {hw.DiagnosticDisclaimer}");
        _rtbSummary.Text = string.Join(Environment.NewLine, lines);
    }

    private void ExportReport(bool html)
    {
        if (_svc.LastHardwareSnapshot == null) return;
        var path = html
            ? _svc.Reporting.ExportHardwareReportHtml(_svc.LastHardwareSnapshot)
            : _svc.Reporting.ExportHardwareReportTxt(_svc.LastHardwareSnapshot);
        MessageBox.Show(this, $"Diagnostic report saved to:\n{path}", "Report Exported", MessageBoxButtons.OK, MessageBoxIcon.Information);
        try { Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true }); } catch { }
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        _lblStatus.ForeColor = palette.TextSecondary;
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}
