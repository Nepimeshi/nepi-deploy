using NepiDeploy.Core.Models;

namespace NepiDeploy.Catalog;

/// <summary>
/// Supplies realistic approximate download sizes (in bytes) when a package has not yet been
/// downloaded or queried online, so technicians can budget USB drive space at a glance.
/// Once resolved online or downloaded to disk, exact byte sizes always take precedence.
/// </summary>
public static class PackageSizeEstimates
{
    private const long MB = 1024L * 1024L;
    private const long GB = 1024L * 1024L * 1024L;

    private static readonly Dictionary<string, long> Estimates = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ms-office-365-apps"] = (long)(3.8 * GB),
        ["ms-office-2024"] = (long)(3.6 * GB),
        ["ms-office-2021"] = (long)(3.4 * GB),
        ["ms-office-2019"] = (long)(3.2 * GB),
        ["ms-office-2016"] = (long)(2.8 * GB),
        ["ms-office-2013"] = (long)(2.4 * GB),
        ["ms-project"] = (long)(2.2 * GB),
        ["ms-visio"] = (long)(2.2 * GB),
        ["libreoffice"] = 345 * MB,
        ["libreoffice-pdf-doc"] = 345 * MB,
        ["google-chrome-enterprise"] = 168 * MB,
        ["mozilla-firefox"] = 66 * MB,
        ["mozilla-firefox-esr"] = 64 * MB,
        ["microsoft-edge-enterprise"] = 175 * MB,
        ["adobe-acrobat-reader"] = 410 * MB,
        ["sumatrapdf"] = 9 * MB,
        ["7zip"] = 2 * MB,
        ["vlc"] = 43 * MB,
        ["notepadplusplus"] = 5 * MB,
        ["everything-search"] = 2 * MB,
        ["sharex"] = 9 * MB,
        ["microsoft-powertoys"] = 265 * MB,
        ["windows-terminal"] = 45 * MB,
        ["idm"] = 12 * MB,
        ["fdm"] = 42 * MB,
        ["vcredist-2015-2022"] = 25 * MB,
        ["dotnet-desktop-runtime-8"] = 56 * MB,
        ["directx-enduser-runtime"] = 96 * MB,
        ["java-temurin-21"] = 48 * MB,
        ["hwinfo64"] = 14 * MB,
        ["cpu-z"] = 4 * MB,
        ["gpu-z"] = 10 * MB,
        ["hwmonitor"] = 3 * MB,
        ["crystaldiskinfo"] = 8 * MB,
        ["crystaldiskmark"] = 6 * MB,
        ["aida64"] = 55 * MB,
        ["furmark"] = 24 * MB,
        ["occt"] = 78 * MB,
        ["unigine-superposition"] = (long)(1.5 * GB),
        ["3dmark"] = (long)(6.2 * GB),
        ["cinebench"] = (long)(1.2 * GB),
        ["prime95"] = 11 * MB,
        ["memtest86"] = 14 * MB,
        ["memtest86-plus"] = 3 * MB,
        ["nvidia-geforce-game-ready"] = 690 * MB,
        ["nvidia-studio-driver"] = 680 * MB,
        ["amd-radeon-adrenalin"] = 720 * MB,
        ["amd-radeon-pro"] = 690 * MB,
        ["intel-arc-iris-graphics"] = 640 * MB,
        ["msi-afterburner"] = 55 * MB,
        ["ddu"] = 2 * MB,
        ["advanced-ip-scanner"] = 20 * MB,
        ["angry-ip-scanner"] = 3 * MB,
        ["wireshark"] = 84 * MB,
        ["nmap"] = 28 * MB,
        ["winmtr"] = 2 * MB,
        ["putty"] = 2 * MB,
        ["iperf3"] = 2 * MB,
        ["ventoy"] = 16 * MB,
        ["rufus"] = 2 * MB,
        ["rescuezilla-iso"] = (long)(1.3 * GB),
        ["wincdemu"] = 3 * MB,
        ["anyburn"] = 5 * MB,
        ["poweriso"] = 10 * MB,
        ["sysinternals-suite"] = 357 * MB,
        ["sysinternals-autoruns"] = 4 * MB,
        ["sysinternals-procexp"] = 4 * MB,
        ["bluescreenview"] = 1 * MB,
        ["revo-uninstaller"] = 12 * MB,
        ["wiztree"] = 5 * MB,
        ["treesize"] = 15 * MB,
        ["windirstat"] = 3 * MB,
        ["nepi-dns"] = 156 * MB,
        ["pdanet-windows"] = 6 * MB,
        ["pdanet-android-apk"] = 2 * MB
    };

    public static long GetEstimatedBytes(PackageManifest manifest)
    {
        var variantSize = manifest.Variants.FirstOrDefault(v => v.ExpectedFileSizeBytes > 0)?.ExpectedFileSizeBytes ?? 0;
        if (variantSize > 0) return variantSize;
        if (Estimates.TryGetValue(manifest.Id, out var est)) return est;
        return 25 * MB;
    }
}
