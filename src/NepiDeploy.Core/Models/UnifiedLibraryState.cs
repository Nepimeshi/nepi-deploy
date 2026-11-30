using System.Text.Json;

namespace NepiDeploy.Core.Models;

/// <summary>
/// Persists user selections, failed download markers, failed install markers,
/// and discovered update versions across restarts (Settings/library-state.json).
/// </summary>
public sealed class UnifiedLibraryState
{
    public HashSet<string> SelectedPackageIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> CollapsedCategories { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> FailedDownloadReasons { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, bool> VerificationFailedPackages { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> DiscoveredOnlineVersions { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, InstallStatus> LastRecordedInstallStatuses { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> LastRecordedInstallMessages { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public enum UnifiedDownloadBadge
{
    NotDownloaded,
    Downloading,
    Paused,
    Downloaded,
    VerificationFailed,
    UpdateAvailable
}

public enum UnifiedInstallBadge
{
    NotInstalled,
    Installing,
    Installed,
    Failed,
    AlreadyInstalled,
    RebootRequired,
    ActivationRequired
}

public static class UnifiedStatusText
{
    public static string FormatDownload(UnifiedDownloadBadge badge, double? pct = null) => badge switch
    {
        UnifiedDownloadBadge.NotDownloaded => "Not Downloaded",
        UnifiedDownloadBadge.Downloading => pct.HasValue ? $"Downloading {pct.Value:0}%" : "Downloading",
        UnifiedDownloadBadge.Paused => "Paused",
        UnifiedDownloadBadge.Downloaded => "Downloaded",
        UnifiedDownloadBadge.VerificationFailed => "Verification Failed",
        UnifiedDownloadBadge.UpdateAvailable => "Update Available",
        _ => "Not Downloaded"
    };

    public static string FormatInstall(UnifiedInstallBadge badge) => badge switch
    {
        UnifiedInstallBadge.NotInstalled => "Not Installed",
        UnifiedInstallBadge.Installing => "Installing",
        UnifiedInstallBadge.Installed => "Installed",
        UnifiedInstallBadge.Failed => "Failed",
        UnifiedInstallBadge.AlreadyInstalled => "Already Installed",
        UnifiedInstallBadge.RebootRequired => "Reboot Required",
        UnifiedInstallBadge.ActivationRequired => "Activation Required",
        _ => "Not Installed"
    };
}

public sealed class UnifiedLibraryStateStore
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
    private readonly string _filePath;
    private readonly object _sync = new();

    public UnifiedLibraryStateStore(string settingsDirectory)
    {
        _filePath = Path.Combine(settingsDirectory, "library-state.json");
    }

    public UnifiedLibraryState Load()
    {
        lock (_sync)
        {
            try
            {
                if (!File.Exists(_filePath)) return new UnifiedLibraryState();
                return JsonSerializer.Deserialize<UnifiedLibraryState>(File.ReadAllText(_filePath)) ?? new UnifiedLibraryState();
            }
            catch
            {
                return new UnifiedLibraryState();
            }
        }
    }

    public void Save(UnifiedLibraryState state)
    {
        lock (_sync)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
                File.WriteAllText(_filePath, JsonSerializer.Serialize(state, JsonOpts));
            }
            catch { }
        }
    }
}
