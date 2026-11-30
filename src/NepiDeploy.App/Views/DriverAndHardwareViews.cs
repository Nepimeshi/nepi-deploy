using System.Diagnostics;
using NepiDeploy.App.Theme;
using NepiDeploy.Catalog;
using NepiDeploy.Core;
using NepiDeploy.Core.Models;
using NepiDeploy.Hardware;

namespace NepiDeploy.App.Views;

public sealed class DriverManagerView : UserControl, IRefreshableView
{
    private readonly AppServices _svc;
    private ThemePalette _palette;
    private readonly DataGridView _gridGpus;
    private readonly DataGridView _gridDrivers;
    private readonly Label _lblStatus = new();

    public DriverManagerView(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        _palette = palette;
        Dock = DockStyle.Fill;
        Padding = new Padding(18, 12, 18, 14);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, NativeUiHelpers.S(this, 165)));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var hdr = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 8) };
        var btnScan = NativeUiHelpers.CreateStyledButton("Detect GPUs", palette, primary: true, height: 32);
        btnScan.Click += async (_, _) => await DetectGpusAsync();
        var btnRestore = NativeUiHelpers.CreateStyledButton("Create Restore Point", palette, height: 32);
        btnRestore.Click += (_, _) =>
        {
            var r = HardwareDetectionService.TryCreateSystemRestorePoint("Nepi Deploy Manual Driver Checkpoint");
            MessageBox.Show(this, r.Message, "System Restore Point", MessageBoxButtons.OK, r.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        };
        var btnDdu = NativeUiHelpers.CreateStyledButton("Launch DDU (Safe Mode Tool)", palette, danger: true, height: 32);
        btnDdu.Click += async (_, _) => await LaunchDduWithWarningAsync();
        hdr.Controls.AddRange(new Control[] { btnScan, btnRestore, btnDdu });
        root.Controls.Add(hdr, 0, 0);

        _gridGpus = NativeUiHelpers.CreateModernGrid(palette);
        _gridGpus.Columns.Add("vendor", "Vendor");
        _gridGpus.Columns.Add("model", "Detected GPU Model");
        _gridGpus.Columns.Add("vram", "VRAM");
        _gridGpus.Columns.Add("drv", "Current Driver");
        _gridGpus.Columns.Add("date", "Driver Date");
        _gridGpus.Columns.Add("hwid", "Hardware ID (PCI)");
        _gridGpus.Columns["vendor"]!.FillWeight = 10;
        _gridGpus.Columns["model"]!.FillWeight = 26;
        _gridGpus.Columns["vram"]!.FillWeight = 10;
        _gridGpus.Columns["drv"]!.FillWeight = 15;
        _gridGpus.Columns["date"]!.FillWeight = 11;
        _gridGpus.Columns["hwid"]!.FillWeight = 28;
        root.Controls.Add(_gridGpus, 0, 1);

        var drvBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 12, 0, 8) };
        var btnInstallDrv = NativeUiHelpers.CreateStyledButton("Verify & Install Selected Driver", palette, primary: true, height: 32);
        btnInstallDrv.Click += async (_, _) => await InstallSelectedDriverAsync();
        var btnImportDrv = NativeUiHelpers.CreateStyledButton("Import Official Offline Driver", palette, height: 32);
        btnImportDrv.Click += async (_, _) => await ImportDriverAsync();
        var btnVendorSite = NativeUiHelpers.CreateStyledButton("Open Vendor Download Page", palette, height: 32);
        btnVendorSite.Click += (_, _) => OpenSelectedVendorPage();
        drvBar.Controls.AddRange(new Control[] { btnInstallDrv, btnImportDrv, btnVendorSite });
        root.Controls.Add(drvBar, 0, 2);

        _gridDrivers = NativeUiHelpers.CreateModernGrid(palette);
        _gridDrivers.Columns.Add("pkg", "Driver Package");
        _gridDrivers.Columns.Add("vendor", "Vendor");
        _gridDrivers.Columns.Add("off", "Offline Status");
        _gridDrivers.Columns.Add("compat", "Hardware Compatibility");
        _gridDrivers.Columns.Add("sig", "Signature");
        _gridDrivers.Columns["pkg"]!.FillWeight = 26;
        _gridDrivers.Columns["vendor"]!.FillWeight = 10;
        _gridDrivers.Columns["off"]!.FillWeight = 15;
        _gridDrivers.Columns["compat"]!.FillWeight = 33;
        _gridDrivers.Columns["sig"]!.FillWeight = 16;
        root.Controls.Add(_gridDrivers, 0, 3);

        _lblStatus.UseMnemonic = false;
        _lblStatus.Text = "Safety Rule: Incompatible graphics drivers are blocked automatically and existing drivers are never removed without confirmation.";
        _lblStatus.AutoSize = true;
        _lblStatus.Padding = new Padding(0, 8, 0, 0);
        _lblStatus.Tag = "secondary";
        root.Controls.Add(_lblStatus, 0, 4);

        Controls.Add(root);
        ApplyTheme(palette);
    }

    public void RefreshView()
    {
        if (_svc.LastHardwareSnapshot == null) _ = DetectGpusAsync();
        else PopulateLists(_svc.LastHardwareSnapshot);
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
        _gridGpus.Rows.Clear();
        foreach (var g in snap.Gpus)
            _gridGpus.Rows.Add(g.Vendor.ToString(), g.Model, PackageMetadataHelpers.FormatBytes(g.VramBytes), g.DriverVersion, g.DriverDate, g.HardwareId);

        var downloaded = _svc.Storage.LoadDownloadedLibrary();
        var driverManifests = _svc.Catalog.Query(new CatalogQuery { Category = PackageCategory.GPUDrivers, Limit = 0 });

        _gridDrivers.Rows.Clear();
        foreach (var m in driverManifests)
        {
            var copies = downloaded.Where(d => d.PackageId.Equals(m.Id, StringComparison.OrdinalIgnoreCase)).ToList();
            var compat = _svc.Hardware.AssessDriverCompatibility(m, ArchitectureType.X64, snap);
            int idx = _gridDrivers.Rows.Add(
                m.Name,
                m.DriverGpuVendor?.ToString() ?? "Any",
                copies.Count > 0 ? $"Ready ({copies.Count} ver)" : "Not Downloaded",
                compat.IsCompatible ? $"COMPATIBLE — {compat.MatchedGpu?.Model}" : $"MISMATCH — {compat.Summary}",
                copies.FirstOrDefault()?.SignatureStatus.ToString() ?? "-"
            );
            var row = _gridDrivers.Rows[idx];
            row.Tag = (m, copies.FirstOrDefault(), compat);
            row.Cells["compat"].Style.ForeColor = compat.IsCompatible ? _palette.Success : _palette.Danger;
            row.Cells["off"].Style.ForeColor = copies.Count > 0 ? _palette.Success : _palette.TextSecondary;
        }
    }

    private async Task InstallSelectedDriverAsync()
    {
        if (_gridDrivers.SelectedRows.Count == 0) return;
        var (manifest, record, compat) = ((PackageManifest, DownloadedPackageRecord?, DriverCompatibilityAssessment))_gridDrivers.SelectedRows[0].Tag!;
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
            $"Confirm Graphics Driver Installation:\n\nPackage: {manifest.Name} (v{record.Version})\nTarget GPU: {compat.MatchedGpu?.Model}\nCurrent Driver: {compat.MatchedGpu?.DriverVersion}\nSignature: {record.SignatureStatus} ({record.SignerSubject ?? "Unverified"})\n\nWarning: Display flickering or brief blackout may occur.\nProceed?",
            "Confirm Graphics Driver Install", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;

        var res = await _svc.Executor.ExecuteAsync(manifest, record, silent: false, createRestorePointForDrivers: _svc.Settings.CreateRestorePointBeforeDriverInstall, safetyConfirmed: true);
        MessageBox.Show(this, $"{res.Status}\n\n{res.Message}", "Driver Installation Result", MessageBoxButtons.OK,
            res.Status == InstallStatus.Failed ? MessageBoxIcon.Error : MessageBoxIcon.Information);
        await DetectGpusAsync();
    }

    private async Task ImportDriverAsync()
    {
        if (_gridDrivers.SelectedRows.Count == 0)
        {
            MessageBox.Show(this, "Select a GPU driver entry (NVIDIA, AMD, or Intel) first.", "Select Driver Entry", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var (manifest, _, _) = ((PackageManifest, DownloadedPackageRecord?, DriverCompatibilityAssessment))_gridDrivers.SelectedRows[0].Tag!;
        using var ofd = new OpenFileDialog { Title = $"Import Official Offline Driver for {manifest.Name}", Filter = "Driver Packages (*.exe;*.zip)|*.exe;*.zip|All Files|*.*" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;

        var rec = await _svc.Downloads.ImportLocalPackageAsync(manifest, manifest.GetDefaultVariant(), ofd.FileName, Path.GetFileNameWithoutExtension(ofd.FileName));
        MessageBox.Show(this, $"Imported {rec.FileName}\nSignature: {rec.SignatureStatus} ({rec.SignerSubject ?? "N/A"})\nSHA-256: {rec.Sha256}", "Driver Imported", MessageBoxButtons.OK, MessageBoxIcon.Information);
        RefreshView();
    }

    private void OpenSelectedVendorPage()
    {
        if (_gridDrivers.SelectedRows.Count == 0) return;
        var (manifest, _, _) = ((PackageManifest, DownloadedPackageRecord?, DriverCompatibilityAssessment))_gridDrivers.SelectedRows[0].Tag!;
        if (!string.IsNullOrWhiteSpace(manifest.Source.OfficialPageUrl))
            try { Process.Start(new ProcessStartInfo { FileName = manifest.Source.OfficialPageUrl, UseShellExecute = true }); } catch { }
    }

    private async Task LaunchDduWithWarningAsync()
    {
        var ddu = _svc.Catalog.GetById("ddu");
        if (ddu == null) return;
        if (MessageBox.Show(this, ddu.SafetyWarningMessage, "DDU — Advanced Graphics Driver Cleanup Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        var rec = _svc.Storage.LoadDownloadedLibrary().FirstOrDefault(r => r.PackageId == "ddu");
        if (rec == null)
        {
            MessageBox.Show(this, "DDU package is not yet stored offline. Download official DDU from wagnardsoft.com and import it via Software Catalog.", "DDU Not Stored Offline", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
        Padding = new Padding(18, 12, 18, 14);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 10) };
        var btnCollect = NativeUiHelpers.CreateStyledButton("Collect Hardware Info", palette, primary: true, height: 32);
        btnCollect.Click += async (_, _) => await CollectAsync();
        var btnHtml = NativeUiHelpers.CreateStyledButton("Export HTML Report", palette, height: 32);
        btnHtml.Click += (_, _) => ExportReport(html: true);
        var btnTxt = NativeUiHelpers.CreateStyledButton("Export TXT Report", palette, height: 32);
        btnTxt.Click += (_, _) => ExportReport(html: false);
        bar.Controls.AddRange(new Control[] { btnCollect, btnHtml, btnTxt });
        root.Controls.Add(bar, 0, 0);

        _rtbSummary.Dock = DockStyle.Fill;
        _rtbSummary.ReadOnly = true;
        _rtbSummary.Font = new Font("Consolas", 9.5f);
        _rtbSummary.BorderStyle = BorderStyle.FixedSingle;
        root.Controls.Add(_rtbSummary, 0, 1);

        _lblStatus.UseMnemonic = false;
        _lblStatus.AutoSize = true;
        _lblStatus.Padding = new Padding(0, 6, 0, 0);
        _lblStatus.Tag = "secondary";
        _lblStatus.Text = "Click 'Collect Hardware Info' to inspect CPU, GPU, RAM, Motherboard, BIOS, Storage/SMART, and Windows OS.";
        root.Controls.Add(_lblStatus, 0, 2);

        Controls.Add(root);
        ApplyTheme(palette);
    }

    public void RefreshView()
    {
        if (_svc.LastHardwareSnapshot == null) _ = CollectAsync();
        else RenderSnapshot(_svc.LastHardwareSnapshot);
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
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}
