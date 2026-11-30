using System.Net;
using System.Text;
using System.Text.Json;
using NepiDeploy.Core;
using NepiDeploy.Core.Storage;
using NepiDeploy.Hardware;
using NepiDeploy.Install;

namespace NepiDeploy.Reporting;

public sealed class InstallHistoryEntry
{
    public string EntryId { get; set; } = Guid.NewGuid().ToString("N");
    public string MachineName { get; set; } = Environment.MachineName;
    public string PackageId { get; set; } = string.Empty;
    public string PackageName { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public PackageType PackageType { get; set; }
    public InstallStatus Status { get; set; }
    public int? ExitCode { get; set; }
    public string ResultMessage { get; set; } = string.Empty;
    public string? VerificationEvidence { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset CompletedAtUtc { get; set; }
}

public sealed class DiagnosticHistoryEntry
{
    public string EntryId { get; set; } = Guid.NewGuid().ToString("N");
    public string MachineName { get; set; } = Environment.MachineName;
    public string ToolOrAction { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public string? ExportedReportRelativePath { get; set; }
    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Manages persistent installation & diagnostic history (bounded in memory) and generates
/// TXT, HTML, and CSV installation and hardware diagnostic reports offline.
/// </summary>
public sealed class ReportingAndHistoryService
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
    private readonly PortableStorageManager _storage;
    private readonly object _sync = new();
    private const int MaxStoredHistoryRecords = 1500;

    public ReportingAndHistoryService(PortableStorageManager storage)
    {
        _storage = storage;
    }

    public void RecordInstall(InstallQueueItem item)
    {
        lock (_sync)
        {
            var list = LoadInstallHistory();
            list.Insert(0, new InstallHistoryEntry
            {
                MachineName = Environment.MachineName,
                PackageId = item.PackageId,
                PackageName = item.PackageName,
                Version = item.DetectedVersion ?? item.Version,
                PackageType = item.PackageType,
                Status = item.Status,
                ExitCode = item.ExitCode,
                ResultMessage = item.ResultMessage,
                VerificationEvidence = item.VerificationEvidence,
                StartedAtUtc = item.StartedAtUtc ?? DateTimeOffset.UtcNow,
                CompletedAtUtc = item.CompletedAtUtc ?? DateTimeOffset.UtcNow
            });
            if (list.Count > MaxStoredHistoryRecords) list = list.Take(MaxStoredHistoryRecords).ToList();
            SaveJson(_storage.InstallHistoryPath, list);
        }
    }

    public void RecordDiagnostic(string toolOrAction, string category, string notes, string? reportPath = null)
    {
        lock (_sync)
        {
            var list = LoadDiagnosticHistory();
            list.Insert(0, new DiagnosticHistoryEntry
            {
                MachineName = Environment.MachineName,
                ToolOrAction = toolOrAction,
                Category = category,
                Notes = notes,
                ExportedReportRelativePath = string.IsNullOrWhiteSpace(reportPath) ? null : _storage.ToRelativePath(reportPath),
                TimestampUtc = DateTimeOffset.UtcNow
            });
            if (list.Count > MaxStoredHistoryRecords) list = list.Take(MaxStoredHistoryRecords).ToList();
            SaveJson(_storage.DiagnosticHistoryPath, list);
        }
    }

    public List<InstallHistoryEntry> LoadInstallHistory(int limit = 300)
    {
        lock (_sync)
        {
            var list = LoadJson<List<InstallHistoryEntry>>(_storage.InstallHistoryPath) ?? new();
            return limit > 0 ? list.Take(limit).ToList() : list;
        }
    }

    public List<DiagnosticHistoryEntry> LoadDiagnosticHistory(int limit = 300)
    {
        lock (_sync)
        {
            var list = LoadJson<List<DiagnosticHistoryEntry>>(_storage.DiagnosticHistoryPath) ?? new();
            return limit > 0 ? list.Take(limit).ToList() : list;
        }
    }

    public string ExportInstallationReportTxt(IEnumerable<InstallHistoryEntry> entries, string? customFilePath = null)
    {
        var path = customFilePath ?? Path.Combine(_storage.ReportsDirectory, $"InstallReport_{Environment.MachineName}_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var sb = new StringBuilder();
        sb.AppendLine("NEPI DEPLOY — INSTALLATION & VERIFICATION REPORT");
        sb.AppendLine(new string('=', 72));
        sb.AppendLine($"Computer:  {Environment.MachineName}");
        sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();

        foreach (var e in entries)
        {
            sb.AppendLine($"- {e.PackageName} (v{e.Version})");
            sb.AppendLine($"  Status:   {e.Status}{(e.ExitCode.HasValue ? $" (ExitCode {e.ExitCode})" : "")}");
            sb.AppendLine($"  Time:     {e.StartedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss} -> {e.CompletedAtUtc.ToLocalTime():HH:mm:ss}");
            sb.AppendLine($"  Result:   {e.ResultMessage}");
            if (!string.IsNullOrWhiteSpace(e.VerificationEvidence))
                sb.AppendLine($"  Evidence: {e.VerificationEvidence}");
            sb.AppendLine();
        }

        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public string ExportInstallationReportCsv(IEnumerable<InstallHistoryEntry> entries, string? customFilePath = null)
    {
        var path = customFilePath ?? Path.Combine(_storage.ReportsDirectory, $"InstallReport_{Environment.MachineName}_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var sb = new StringBuilder();
        sb.AppendLine("MachineName,PackageName,Version,PackageType,Status,ExitCode,StartedLocal,CompletedLocal,Result,VerificationEvidence");
        foreach (var e in entries)
        {
            sb.AppendLine(string.Join(",",
                Csv(e.MachineName),
                Csv(e.PackageName),
                Csv(e.Version),
                Csv(e.PackageType.ToString()),
                Csv(e.Status.ToString()),
                Csv(e.ExitCode?.ToString() ?? ""),
                Csv(e.StartedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")),
                Csv(e.CompletedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")),
                Csv(e.ResultMessage),
                Csv(e.VerificationEvidence ?? "")));
        }
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public string ExportInstallationReportHtml(IEnumerable<InstallHistoryEntry> entries, string? customFilePath = null)
    {
        var path = customFilePath ?? Path.Combine(_storage.ReportsDirectory, $"InstallReport_{Environment.MachineName}_{DateTime.Now:yyyyMMdd_HHmmss}.html");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang='en'><head><meta charset='utf-8'><title>Nepi Deploy Installation Report</title>");
        sb.AppendLine("<style>body{font-family:Segoe UI,Arial,sans-serif;background:#11151c;color:#e6edf3;padding:24px;}h1{color:#58a6ff;}table{width:100%;border-collapse:collapse;margin-top:16px;}th,td{border:1px solid #30363d;padding:8px 10px;text-align:left;font-size:13px;}th{background:#161b22;}.ok{color:#3fb950;font-weight:600;}.warn{color:#d29922;}.err{color:#f85149;font-weight:600;}</style></head><body>");
        sb.AppendLine($"<h1>Nepi Deploy — Installation Report</h1><p>Host: <strong>{Esc(Environment.MachineName)}</strong> | Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}</p>");
        sb.AppendLine("<table><thead><tr><th>Application</th><th>Version</th><th>Type</th><th>Status</th><th>Result & Verification</th><th>Completed</th></tr></thead><tbody>");
        foreach (var e in entries)
        {
            var cls = e.Status is InstallStatus.InstalledAndVerified or InstallStatus.AlreadyInstalled ? "ok"
                : e.Status == InstallStatus.Failed ? "err" : "warn";
            sb.AppendLine($"<tr><td>{Esc(e.PackageName)}</td><td>{Esc(e.Version)}</td><td>{Esc(e.PackageType.ToString())}</td><td class='{cls}'>{Esc(e.Status.ToString())}</td><td>{Esc(e.ResultMessage)}</td><td>{e.CompletedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}</td></tr>");
        }
        sb.AppendLine("</tbody></table></body></html>");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public string ExportHardwareReportTxt(HardwareSnapshot hw, string? customFilePath = null)
    {
        var path = customFilePath ?? Path.Combine(_storage.ReportsDirectory, $"HardwareReport_{hw.Os.ComputerName}_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var sb = new StringBuilder();
        sb.AppendLine("NEPI DEPLOY — HARDWARE DIAGNOSTIC REPORT");
        sb.AppendLine(new string('=', 72));
        sb.AppendLine($"Computer:  {hw.Os.ComputerName}");
        sb.AppendLine($"Collected: {hw.CollectedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();
        sb.AppendLine("[SECTION 1 — DATA OBTAINED DIRECTLY FROM WINDOWS (WMI / WIN32)]");
        sb.AppendLine($"OS:          {hw.Os.Edition} | Version {hw.Os.Version} | Build {hw.Os.BuildNumber} | {hw.Os.Architecture}");
        sb.AppendLine($"Activation:  {hw.Os.ActivationStatus}");
        sb.AppendLine($"CPU:         {hw.Cpu.Model} ({hw.Cpu.Manufacturer}) | {hw.Cpu.Cores}C/{hw.Cpu.Threads}T | {hw.Cpu.Architecture} | Max {hw.Cpu.MaxClockMhz} MHz");
        sb.AppendLine($"Motherboard: {hw.Motherboard.Manufacturer} {hw.Motherboard.Model} | BIOS {hw.Motherboard.BiosVersion} ({hw.Motherboard.BiosReleaseDate})");
        sb.AppendLine($"RAM:         {PackageMetadataHelpers.FormatBytes(hw.Ram.TotalPhysicalBytes)} total ({PackageMetadataHelpers.FormatBytes(hw.Ram.AvailablePhysicalBytes)} available) | Type: {hw.Ram.PrimaryMemoryType}");
        foreach (var m in hw.Ram.Modules)
            sb.AppendLine($"  - Slot {m.Slot}: {PackageMetadataHelpers.FormatBytes(m.CapacityBytes)} {m.MemoryType} @ {m.SpeedMhz} MHz ({m.Manufacturer} {m.PartNumber})");
        sb.AppendLine("GPUs:");
        foreach (var g in hw.Gpus)
            sb.AppendLine($"  - [{g.Vendor}] {g.Model} | VRAM: {PackageMetadataHelpers.FormatBytes(g.VramBytes)} | Driver: {g.DriverVersion} ({g.DriverDate}) | HWID: {g.HardwareId}");
        sb.AppendLine("Storage:");
        foreach (var d in hw.StorageDrives)
            sb.AppendLine($"  - {d.Model} | {PackageMetadataHelpers.FormatBytes(d.CapacityBytes)} | {d.DriveType} ({d.InterfaceType}) | Health: {d.HealthStatus} | {d.SmartSummary}");

        sb.AppendLine();
        sb.AppendLine("[SECTION 2 — INFORMATION SUPPLIED BY EXTERNAL UTILITIES]");
        if (hw.ExternalToolNotes.Count == 0)
            sb.AppendLine("  None recorded in this snapshot. Launch HWiNFO64 / CrystalDiskInfo / CPU-Z from Diagnostics for extended sensor dumps.");
        else
            foreach (var n in hw.ExternalToolNotes) sb.AppendLine($"  - {n}");

        sb.AppendLine();
        sb.AppendLine("[SECTION 3 — INFORMATION THAT COULD NOT BE DETECTED]");
        if (hw.UndetectableItems.Count == 0)
            sb.AppendLine("  All primary Windows WMI queries succeeded.");
        else
            foreach (var u in hw.UndetectableItems) sb.AppendLine($"  - {u}");

        sb.AppendLine();
        sb.AppendLine($"DISCLAIMER: {hw.DiagnosticDisclaimer}");

        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        RecordDiagnostic("Hardware Report Export (TXT)", "Hardware", $"Exported {Path.GetFileName(path)}", path);
        return path;
    }

    public string ExportHardwareReportHtml(HardwareSnapshot hw, string? customFilePath = null)
    {
        var path = customFilePath ?? Path.Combine(_storage.ReportsDirectory, $"HardwareReport_{hw.Os.ComputerName}_{DateTime.Now:yyyyMMdd_HHmmss}.html");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang='en'><head><meta charset='utf-8'><title>Nepi Deploy Hardware Diagnostic Report</title>");
        sb.AppendLine("<style>body{font-family:Segoe UI,Arial,sans-serif;background:#11151c;color:#e6edf3;padding:24px;line-height:1.5;}h1,h2{color:#58a6ff;}section{background:#161b22;border:1px solid #30363d;border-radius:6px;padding:16px;margin-bottom:16px;}table{width:100%;border-collapse:collapse;}th,td{border:1px solid #30363d;padding:7px 10px;text-align:left;font-size:13px;}th{background:#0d1117;color:#8b949e;}.tag{display:inline-block;padding:2px 8px;border-radius:4px;font-size:12px;background:#1f6feb33;color:#58a6ff;}.warn{color:#d29922;}</style></head><body>");
        sb.AppendLine($"<h1>Nepi Deploy — Hardware Diagnostic Report</h1><p>Host: <strong>{Esc(hw.Os.ComputerName)}</strong> | Collected: {hw.CollectedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}</p>");

        sb.AppendLine("<section><h2>1. Windows-Direct Hardware & OS Identification <span class='tag'>Windows WMI / Win32</span></h2><table>");
        sb.AppendLine($"<tr><th>Operating System</th><td>{Esc(hw.Os.Edition)} — Version {Esc(hw.Os.Version)} (Build {Esc(hw.Os.BuildNumber)}, {Esc(hw.Os.Architecture)}) | Activation: {Esc(hw.Os.ActivationStatus)}</td></tr>");
        sb.AppendLine($"<tr><th>CPU</th><td>{Esc(hw.Cpu.Model)} ({Esc(hw.Cpu.Manufacturer)}) — {hw.Cpu.Cores} Cores / {hw.Cpu.Threads} Threads, {Esc(hw.Cpu.Architecture)}, Max {hw.Cpu.MaxClockMhz} MHz</td></tr>");
        sb.AppendLine($"<tr><th>Motherboard & BIOS</th><td>{Esc(hw.Motherboard.Manufacturer)} {Esc(hw.Motherboard.Model)} | BIOS {Esc(hw.Motherboard.BiosVersion)} ({Esc(hw.Motherboard.BiosReleaseDate)})</td></tr>");
        sb.AppendLine($"<tr><th>Memory (RAM)</th><td>{PackageMetadataHelpers.FormatBytes(hw.Ram.TotalPhysicalBytes)} total ({PackageMetadataHelpers.FormatBytes(hw.Ram.AvailablePhysicalBytes)} available) — {Esc(hw.Ram.PrimaryMemoryType)} ({hw.Ram.Modules.Count} module(s))</td></tr>");
        sb.AppendLine("</table><h3>Graphics Adapters</h3><table><thead><tr><th>Vendor</th><th>Model</th><th>VRAM</th><th>Driver Version</th><th>Date</th><th>Hardware ID</th></tr></thead><tbody>");
        foreach (var g in hw.Gpus)
            sb.AppendLine($"<tr><td>{Esc(g.Vendor.ToString())}</td><td>{Esc(g.Model)}</td><td>{PackageMetadataHelpers.FormatBytes(g.VramBytes)}</td><td>{Esc(g.DriverVersion)}</td><td>{Esc(g.DriverDate)}</td><td>{Esc(g.HardwareId)}</td></tr>");
        sb.AppendLine("</tbody></table><h3>Storage Drives</h3><table><thead><tr><th>Model</th><th>Capacity</th><th>Type</th><th>Health</th><th>SMART</th></tr></thead><tbody>");
        foreach (var d in hw.StorageDrives)
            sb.AppendLine($"<tr><td>{Esc(d.Model)}</td><td>{PackageMetadataHelpers.FormatBytes(d.CapacityBytes)}</td><td>{Esc(d.DriveType)} ({Esc(d.InterfaceType)})</td><td>{Esc(d.HealthStatus)}</td><td>{Esc(d.SmartSummary)}</td></tr>");
        sb.AppendLine("</tbody></table></section>");

        sb.AppendLine("<section><h2>2. External Utility Data</h2>");
        if (hw.ExternalToolNotes.Count == 0)
            sb.AppendLine("<p>No external utility logs attached. Run portable HWiNFO64, CrystalDiskInfo, or CPU-Z from Diagnostics & Benchmarks for sensor-level metrics.</p>");
        else
            sb.AppendLine("<ul>" + string.Join("", hw.ExternalToolNotes.Select(n => $"<li>{Esc(n)}</li>")) + "</ul>");
        sb.AppendLine("</section>");

        sb.AppendLine("<section><h2>3. Information That Could Not Be Detected</h2>");
        if (hw.UndetectableItems.Count == 0)
            sb.AppendLine("<p>All primary Windows WMI queries succeeded.</p>");
        else
            sb.AppendLine("<ul class='warn'>" + string.Join("", hw.UndetectableItems.Select(u => $"<li>{Esc(u)}</li>")) + "</ul>");
        sb.AppendLine($"<p><em>{Esc(hw.DiagnosticDisclaimer)}</em></p></section>");

        sb.AppendLine("</body></html>");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        RecordDiagnostic("Hardware Report Export (HTML)", "Hardware", $"Exported {Path.GetFileName(path)}", path);
        return path;
    }

    private static string Csv(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
    private static string Esc(string value) => WebUtility.HtmlEncode(value);

    private static T? LoadJson<T>(string path)
    {
        try
        {
            if (!File.Exists(path)) return default;
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path));
        }
        catch { return default; }
    }

    private static void SaveJson<T>(string path, T data)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(data, JsonOpts));
        }
        catch { }
    }
}
