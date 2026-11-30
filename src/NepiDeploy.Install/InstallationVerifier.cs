using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using NepiDeploy.Core;
using NepiDeploy.Core.Models;
using NepiDeploy.Hardware;

namespace NepiDeploy.Install;

public sealed class InstallVerificationResult
{
    public bool IsInstalled { get; set; }
    public string? DetectedVersion { get; set; }
    public string VerificationMethod { get; set; } = "None";
    public string Evidence { get; set; } = string.Empty;
    public InstallStatus SuggestedStatus { get; set; } = InstallStatus.InstalledVerificationInconclusive;
}

public sealed class InstalledOfficeSummary
{
    public bool IsInstalled { get; set; }
    public string Version { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string ProductReleaseIds { get; set; } = string.Empty;
    public string ClientCulture { get; set; } = string.Empty;
}

/// <summary>
/// Independent installation verification using Uninstall registry keys, MSI ProductCode,
/// executable & file version checks, Office Click-to-Run keys, and GPU driver versions.
/// </summary>
public sealed class InstallationVerifier
{
    [DllImport("msi.dll", CharSet = CharSet.Unicode)]
    private static extern int MsiQueryProductStateW(string szProduct);

    private readonly HardwareDetectionService _hardware;

    public InstallationVerifier(HardwareDetectionService hardware)
    {
        _hardware = hardware;
    }

    public InstalledOfficeSummary DetectExistingOffice()
    {
        var summary = new InstalledOfficeSummary();
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Office\ClickToRun\Configuration");
            if (key != null)
            {
                var ids = key.GetValue("ProductReleaseIds")?.ToString();
                if (!string.IsNullOrWhiteSpace(ids))
                {
                    summary.IsInstalled = true;
                    summary.ProductReleaseIds = ids;
                    summary.Version = key.GetValue("VersionToReport")?.ToString() ?? "Unknown";
                    summary.Platform = key.GetValue("Platform")?.ToString() ?? "Unknown";
                    summary.ClientCulture = key.GetValue("ClientCulture")?.ToString() ?? "Unknown";
                    return summary;
                }
            }
        }
        catch { }

        // Check MSI legacy Office (2013/2016 MSI)
        var legacy = FindInUninstallRegistry(new[] { "Microsoft Office Professional", "Microsoft Office Standard", "Microsoft Office Home" });
        if (legacy != null)
        {
            summary.IsInstalled = true;
            summary.ProductReleaseIds = legacy.Value.DisplayName;
            summary.Version = legacy.Value.DisplayVersion;
            summary.Platform = "MSI";
        }
        return summary;
    }

    public InstallVerificationResult Verify(PackageManifest manifest, bool postInstallCheck = false)
    {
        var rule = manifest.Verification;

        // 1. Office Click-to-Run verification
        if (rule.CheckOfficeClickToRun)
        {
            var office = DetectExistingOffice();
            if (office.IsInstalled)
            {
                bool matchesSpecific = string.IsNullOrWhiteSpace(rule.OfficeProductId) ||
                    office.ProductReleaseIds.Contains(rule.OfficeProductId, StringComparison.OrdinalIgnoreCase);

                if (matchesSpecific)
                {
                    return new InstallVerificationResult
                    {
                        IsInstalled = true,
                        DetectedVersion = office.Version,
                        VerificationMethod = "Office Click-to-Run Registry",
                        Evidence = $"ProductReleaseIds={office.ProductReleaseIds}, Platform={office.Platform}, Version={office.Version}",
                        SuggestedStatus = manifest.RequiresOnlineActivation && postInstallCheck
                            ? InstallStatus.ActivationRequired
                            : InstallStatus.InstalledAndVerified
                    };
                }
            }
        }

        // 2. MSI ProductCode verification
        foreach (var code in rule.MsiProductCodes)
        {
            try
            {
                if (MsiQueryProductStateW(code) == 5) // INSTALLSTATE_DEFAULT
                {
                    return new InstallVerificationResult
                    {
                        IsInstalled = true,
                        VerificationMethod = "MSI ProductCode (MsiQueryProductStateW)",
                        Evidence = $"ProductCode {code} is registered as installed.",
                        SuggestedStatus = InstallStatus.InstalledAndVerified
                    };
                }
            }
            catch { }
        }

        // 3. Windows Uninstall Registry verification
        if (rule.UninstallDisplayNames.Count > 0)
        {
            var match = FindInUninstallRegistry(rule.UninstallDisplayNames);
            if (match != null)
            {
                return new InstallVerificationResult
                {
                    IsInstalled = true,
                    DetectedVersion = match.Value.DisplayVersion,
                    VerificationMethod = "Windows Uninstall Registry",
                    Evidence = $"{match.Value.DisplayName} (v{match.Value.DisplayVersion})",
                    SuggestedStatus = manifest.RequiresOnlineActivation && postInstallCheck
                        ? InstallStatus.ActivationRequired
                        : InstallStatus.InstalledAndVerified
                };
            }
        }

        // 4. Executable & File Version verification
        foreach (var rawPath in rule.ExecutablePaths)
        {
            var expanded = Environment.ExpandEnvironmentVariables(rawPath);
            if (File.Exists(expanded))
            {
                string? fileVer = null;
                try { fileVer = FileVersionInfo.GetVersionInfo(expanded).FileVersion; } catch { }
                return new InstallVerificationResult
                {
                    IsInstalled = true,
                    DetectedVersion = fileVer ?? "Detected",
                    VerificationMethod = "Executable Path & File Version",
                    Evidence = $"{expanded} (Version: {fileVer ?? "N/A"})",
                    SuggestedStatus = InstallStatus.InstalledAndVerified
                };
            }
        }

        // 5. GPU Driver verification
        if (rule.CheckGpuDriverVersion && rule.TargetGpuVendor.HasValue)
        {
            var hw = _hardware.CollectInternal();
            var gpu = hw.Gpus.FirstOrDefault(g => g.Vendor == rule.TargetGpuVendor.Value);
            if (gpu != null)
            {
                return new InstallVerificationResult
                {
                    IsInstalled = true,
                    DetectedVersion = gpu.DriverVersion,
                    VerificationMethod = "Windows VideoController Driver",
                    Evidence = $"{gpu.Model} — Driver {gpu.DriverVersion} ({gpu.DriverDate})",
                    SuggestedStatus = InstallStatus.InstalledAndVerified
                };
            }
        }

        return new InstallVerificationResult
        {
            IsInstalled = false,
            VerificationMethod = "Registry / File / WMI",
            Evidence = "No matching installed footprint detected.",
            SuggestedStatus = postInstallCheck
                ? InstallStatus.InstalledVerificationInconclusive
                : InstallStatus.Pending
        };
    }

    private static (string DisplayName, string DisplayVersion)? FindInUninstallRegistry(IEnumerable<string> patterns)
    {
        var roots = new (RegistryKey Hive, string SubKey)[]
        {
            (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
        };

        var patternList = patterns.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        foreach (var (hive, path) in roots)
        {
            try
            {
                using var key = hive.OpenSubKey(path);
                if (key == null) continue;
                foreach (var subName in key.GetSubKeyNames())
                {
                    try
                    {
                        using var sub = key.OpenSubKey(subName);
                        var dn = sub?.GetValue("DisplayName")?.ToString();
                        if (string.IsNullOrWhiteSpace(dn)) continue;

                        if (patternList.Any(p => dn.Contains(p, StringComparison.OrdinalIgnoreCase)))
                        {
                            var dv = sub?.GetValue("DisplayVersion")?.ToString() ?? "Installed";
                            return (dn, dv);
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }
        return null;
    }
}
