namespace NepiDeploy.Core.Models;

public sealed class LicenseInfo
{
    public string LicenseType { get; set; } = "Proprietary";
    public LicenseClassification Classification { get; set; } = LicenseClassification.LicenseNotVerified;
    public bool PersonalUsePermitted { get; set; } = true;
    public bool CommercialUsePermitted { get; set; }
    public bool RedistributionPermitted { get; set; }
    public bool SubscriptionRequired { get; set; }
    public bool PaidActivationRequired { get; set; }
    public string LicenseUrl { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;

    public bool RequiresCommercialWarning =>
        Classification is LicenseClassification.PersonalUseOnly
            or LicenseClassification.PaidCommercialLicenseRequired
            or LicenseClassification.NonCommercialOnly
            or LicenseClassification.FreeWithRestrictions
            or LicenseClassification.LicenseNotVerified
        || !CommercialUsePermitted;
}

public sealed class VerificationRule
{
    public List<string> UninstallDisplayNames { get; set; } = new();
    public List<string> MsiProductCodes { get; set; } = new();
    public List<string> ExecutablePaths { get; set; } = new();
    public string? RegistryKeyPath { get; set; }
    public string? RegistryValueName { get; set; }
    public bool CheckOfficeClickToRun { get; set; }
    public string? OfficeProductId { get; set; }
    public bool CheckGpuDriverVersion { get; set; }
    public GpuVendor? TargetGpuVendor { get; set; }
    public string? MinimumFileVersion { get; set; }
}

public sealed class InstallCommandSpec
{
    public string SilentArgs { get; set; } = string.Empty;
    public string InteractiveArgs { get; set; } = string.Empty;
    public bool RequiresElevation { get; set; } = true;
    public bool SupportsSilentInstall { get; set; } = true;
    public bool MayRequireReboot { get; set; }
    public string? PortableEntryExecutable { get; set; }
    public Dictionary<int, string> ExitCodeMappings { get; set; } = new()
    {
        [0] = "Success",
        [3010] = "Success — Reboot required",
        [1641] = "Success — Installer initiated reboot",
        [1602] = "Cancelled by user",
        [1603] = "Fatal error during installation",
        [1618] = "Another installation is already in progress"
    };
}

public sealed class SourceSpec
{
    /// <summary>Adapter key: DirectUrl, GitHubRelease, MozillaFirefox, AdoptiumTemurin, MicrosoftOdt, PdaNetOfficial, NvidiaDriver, AmdDriver, IntelDriver, OfficialWebManual</summary>
    public string Adapter { get; set; } = "DirectUrl";
    public string OfficialPageUrl { get; set; } = string.Empty;
    public string? DirectDownloadUrl { get; set; }
    public string? GitHubOwner { get; set; }
    public string? GitHubRepo { get; set; }
    public string? GitHubAssetPattern { get; set; }
    public string? GitHubChecksumPattern { get; set; }
    public string? AdapterParameter { get; set; }
    public bool ImportOnly { get; set; }
    public string? ImportGuidance { get; set; }
}

public sealed class PackageVariant
{
    public string VariantId { get; set; } = "default";
    public string DisplayLabel { get; set; } = "Standard (x64)";
    public ArchitectureType Architecture { get; set; } = ArchitectureType.X64;
    public string Language { get; set; } = "en-US";
    public string? Edition { get; set; }
    public string? DownloadUrlOverride { get; set; }
    public string? GitHubAssetPatternOverride { get; set; }
    public string? ExpectedFileName { get; set; }
    public long ExpectedFileSizeBytes { get; set; }
    public string? ExpectedSha256 { get; set; }
}

public sealed class PackageManifest
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public string Version { get; set; } = "Latest";
    public string Description { get; set; } = string.Empty;
    public PackageCategory Category { get; set; }
    public PackageType PackageType { get; set; }
    public string? DiagnosticSubcategory { get; set; }
    public SourceSpec Source { get; set; } = new();
    public List<PackageVariant> Variants { get; set; } = new();
    public List<string> AvailableLanguages { get; set; } = new() { "en-US" };
    public List<string> AvailableEditions { get; set; } = new();
    public string ExpectedSignaturePublisher { get; set; } = string.Empty;
    public bool ExpectAuthenticodeSignature { get; set; } = true;
    public string MinimumWindowsVersion { get; set; } = "Windows 10 (1809)";
    public bool IsOfflineCapable { get; set; } = true;
    public string OfflineLimitationsNote { get; set; } = string.Empty;
    public string ActivationRequirements { get; set; } = "None";
    public bool RequiresOnlineActivation { get; set; }
    public bool IsUnsupportedLegacy { get; set; }
    public bool RequiresSafetyConfirmation { get; set; }
    public string SafetyWarningMessage { get; set; } = string.Empty;
    public bool IsStressTest { get; set; }
    public bool SupportsDurationSetting { get; set; }
    public string? CompanionPackageId { get; set; }
    public string? SetupInstructions { get; set; }
    public string? Changelog { get; set; }
    public LicenseInfo License { get; set; } = new();
    public List<string> Dependencies { get; set; } = new();
    public InstallCommandSpec InstallCommand { get; set; } = new();
    public VerificationRule Verification { get; set; } = new();
    public GpuVendor? DriverGpuVendor { get; set; }
    public List<string> SupportedHardwareHints { get; set; } = new();

    public PackageVariant GetDefaultVariant(ArchitectureType preferredArch = ArchitectureType.X64)
    {
        if (Variants.Count == 0)
        {
            return new PackageVariant
            {
                VariantId = "default",
                DisplayLabel = preferredArch.ToString(),
                Architecture = preferredArch,
                Language = AvailableLanguages.FirstOrDefault() ?? "en-US"
            };
        }

        return Variants.FirstOrDefault(v => v.Architecture == preferredArch)
            ?? Variants.First();
    }
}
