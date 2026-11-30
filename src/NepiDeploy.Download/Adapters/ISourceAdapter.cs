using NepiDeploy.Core;
using NepiDeploy.Core.Models;

namespace NepiDeploy.Download.Adapters;

public sealed class ResolvedDownloadAsset
{
    public bool CanAutoDownload { get; set; }
    public string? DownloadUrl { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string Version { get; set; } = "Latest";
    public long? ExpectedSizeBytes { get; set; }
    public string? AuthoritativeSha256 { get; set; }
    public string? ReleaseDate { get; set; }
    public string? Changelog { get; set; }
    public string? OfficialManualPageUrl { get; set; }
    public string? GuidanceMessage { get; set; }
    public string? CustomUserAgent { get; set; }
    public string? RefererUrl { get; set; }
}

public interface ISourceAdapter
{
    string AdapterKey { get; }
    Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest,
        PackageVariant variant,
        string language,
        HttpClient httpClient,
        CancellationToken ct = default);
}
