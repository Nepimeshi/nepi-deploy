using System.Text.Json;
using System.Text.RegularExpressions;
using NepiDeploy.Core;
using NepiDeploy.Core.Models;

namespace NepiDeploy.Download.Adapters;

public sealed class DirectUrlAdapter : ISourceAdapter
{
    public string AdapterKey => "DirectUrl";

    public Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        var url = variant.DownloadUrlOverride ?? manifest.Source.DirectDownloadUrl;
        if (string.IsNullOrWhiteSpace(url))
        {
            return Task.FromResult(new ResolvedDownloadAsset
            {
                CanAutoDownload = false,
                OfficialManualPageUrl = manifest.Source.OfficialPageUrl,
                GuidanceMessage = manifest.Source.ImportGuidance ?? "No direct URL configured. Download from official site and import locally."
            });
        }

        var fileName = variant.ExpectedFileName;
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = Path.GetFileName(new Uri(url).LocalPath);
            if (string.IsNullOrWhiteSpace(fileName))
                fileName = $"{manifest.Id}-{variant.VariantId}.exe";
        }

        return Task.FromResult(new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = url,
            FileName = fileName,
            Version = manifest.Version,
            ExpectedSizeBytes = variant.ExpectedFileSizeBytes > 0 ? variant.ExpectedFileSizeBytes : null,
            AuthoritativeSha256 = variant.ExpectedSha256,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl
        });
    }
}

public sealed class GitHubReleaseAdapter : ISourceAdapter
{
    public string AdapterKey => "GitHubRelease";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(manifest.Source.GitHubOwner) || string.IsNullOrWhiteSpace(manifest.Source.GitHubRepo))
            throw new InvalidOperationException($"GitHub repository not configured for {manifest.Id}.");

        var apiUrl = $"https://api.github.com/repos/{manifest.Source.GitHubOwner}/{manifest.Source.GitHubRepo}/releases/latest";
        using var req = new HttpRequestMessage(HttpMethod.Get, apiUrl);
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var resp = await httpClient.SendAsync(req, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();

        await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
        var root = doc.RootElement;

        var tag = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() ?? "latest" : "latest";
        var published = root.TryGetProperty("published_at", out var pubProp) ? pubProp.GetString() : null;
        var changelog = root.TryGetProperty("body", out var bodyProp) ? bodyProp.GetString() : null;
        var pattern = variant.GitHubAssetPatternOverride ?? manifest.Source.GitHubAssetPattern ?? @"\.(exe|msi|zip|msixbundle|iso)$";
        var regex = new Regex(pattern, RegexOptions.IgnoreCase);

        string? assetUrl = null;
        string? assetName = null;
        long? assetSize = null;
        string? checksumAssetUrl = null;

        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString() ?? string.Empty;
                var url = asset.GetProperty("browser_download_url").GetString();
                var size = asset.TryGetProperty("size", out var szProp) ? szProp.GetInt64() : 0L;

                if (assetUrl == null && regex.IsMatch(name))
                {
                    assetName = name;
                    assetUrl = url;
                    assetSize = size;
                }

                if (checksumAssetUrl == null &&
                    !string.IsNullOrWhiteSpace(manifest.Source.GitHubChecksumPattern) &&
                    Regex.IsMatch(name, manifest.Source.GitHubChecksumPattern, RegexOptions.IgnoreCase))
                {
                    checksumAssetUrl = url;
                }
            }
        }

        if (string.IsNullOrWhiteSpace(assetUrl) || string.IsNullOrWhiteSpace(assetName))
        {
            return new ResolvedDownloadAsset
            {
                CanAutoDownload = false,
                Version = tag,
                ReleaseDate = published,
                Changelog = changelog,
                OfficialManualPageUrl = manifest.Source.OfficialPageUrl,
                GuidanceMessage = $"Latest release ({tag}) found on GitHub, but no asset matched pattern '{pattern}'. Check official Releases page."
            };
        }

        string? sha256 = ExtractSha256FromText(changelog, assetName);
        if (sha256 == null && !string.IsNullOrWhiteSpace(checksumAssetUrl))
        {
            try
            {
                var checksumText = await httpClient.GetStringAsync(checksumAssetUrl, ct).ConfigureAwait(false);
                sha256 = ExtractSha256FromText(checksumText, assetName);
            }
            catch
            {
                // Optional checksum asset failed; proceed with warning
            }
        }

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = assetUrl,
            FileName = assetName,
            Version = tag,
            ExpectedSizeBytes = assetSize,
            AuthoritativeSha256 = sha256,
            ReleaseDate = published,
            Changelog = changelog,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl
        };
    }

    private static string? ExtractSha256FromText(string? text, string fileName)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        foreach (var line in text.Split('\n'))
        {
            if (line.Contains(fileName, StringComparison.OrdinalIgnoreCase))
            {
                var m = Regex.Match(line, @"\b([a-fA-F0-9]{64})\b");
                if (m.Success) return m.Groups[1].Value.ToLowerInvariant();
            }
        }
        return null;
    }
}

public sealed class MozillaFirefoxAdapter : ISourceAdapter
{
    public string AdapterKey => "MozillaFirefox";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        bool isEsr = string.Equals(manifest.Source.AdapterParameter, "esr", StringComparison.OrdinalIgnoreCase);
        var json = await httpClient.GetStringAsync("https://product-details.mozilla.org/1.0/firefox_versions.json", ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        var ver = isEsr
            ? doc.RootElement.GetProperty("FIREFOX_ESR").GetString() ?? "esr"
            : doc.RootElement.GetProperty("LATEST_FIREFOX_VERSION").GetString() ?? "latest";

        var osParam = variant.Architecture switch
        {
            ArchitectureType.X86 => "win",
            ArchitectureType.Arm64 => "win64-aarch64",
            _ => "win64"
        };

        var lang = string.IsNullOrWhiteSpace(language) || language == "Multi" ? "en-US" : language;
        var product = isEsr ? "firefox-esr-latest-ssl" : "firefox-latest-ssl";
        var url = $"https://download.mozilla.org/?product={product}&os={osParam}&lang={Uri.EscapeDataString(lang)}";

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = url,
            FileName = $"Firefox-{(isEsr ? "ESR-" : "")}{ver}-{osParam}-{lang}.exe",
            Version = ver,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl
        };
    }
}

public sealed class AdoptiumTemurinAdapter : ISourceAdapter
{
    public string AdapterKey => "AdoptiumTemurin";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        var parts = (manifest.Source.AdapterParameter ?? "21|jre").Split('|');
        var major = parts[0];
        var imgType = parts.Length > 1 ? parts[1] : "jre";
        var arch = variant.Architecture == ArchitectureType.X86 ? "x32" : "x64";

        var api = $"https://api.adoptium.net/v3/assets/latest/{major}/hotspot?os=windows&architecture={arch}&image_type={imgType}";
        var json = await httpClient.GetStringAsync(api, ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);

        var first = doc.RootElement.EnumerateArray().FirstOrDefault();
        if (first.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("No Adoptium Temurin release returned for requested architecture.");

        var ver = first.GetProperty("version").GetProperty("semver").GetString() ?? major;
        var installer = first.GetProperty("binary").GetProperty("installer");
        var url = installer.GetProperty("link").GetString()!;
        var name = installer.GetProperty("name").GetString()!;
        var size = installer.GetProperty("size").GetInt64();
        var sha = installer.GetProperty("checksum").GetString();

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = url,
            FileName = name,
            Version = ver,
            ExpectedSizeBytes = size,
            AuthoritativeSha256 = sha,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl
        };
    }
}

public sealed class PdaNetOfficialAdapter : ISourceAdapter
{
    public string AdapterKey => "PdaNetOfficial";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        bool isAndroid = string.Equals(manifest.Source.AdapterParameter, "android", StringComparison.OrdinalIgnoreCase);
        var html = await httpClient.GetStringAsync("https://pdanet.co/install/", ct).ConfigureAwait(false);

        var regex = isAndroid
            ? new Regex(@"https?://pdanet\.co/[^\s""'<>]+\.apk", RegexOptions.IgnoreCase)
            : new Regex(@"https?://pdanet\.co/[^\s""'<>]+\.exe", RegexOptions.IgnoreCase);

        var match = regex.Match(html);
        if (!match.Success)
        {
            return new ResolvedDownloadAsset
            {
                CanAutoDownload = false,
                OfficialManualPageUrl = "https://pdanet.co/install/",
                GuidanceMessage = "Could not locate official link on pdanet.co/install/. Visit https://pdanet.co/install/ directly and import locally. Never use unofficial APK mirrors."
            };
        }

        var url = match.Value;
        var fileName = Path.GetFileName(new Uri(url).LocalPath);
        var verMatch = Regex.Match(fileName, @"(\d{4,5})");
        var version = verMatch.Success ? FormatPdaNetVersion(verMatch.Groups[1].Value) : "Official";

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = url,
            FileName = fileName,
            Version = version,
            OfficialManualPageUrl = "https://pdanet.co/install/"
        };
    }

    private static string FormatPdaNetVersion(string digits)
    {
        if (digits.Length >= 4)
            return $"{digits[0]}.{digits[1]}{digits[2]}.{digits[3..]}";
        return digits;
    }
}

public sealed class SevenZipOfficialAdapter : ISourceAdapter
{
    public string AdapterKey => "SevenZipOfficial";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        var html = await httpClient.GetStringAsync("https://www.7-zip.org/download.html", ct).ConfigureAwait(false);
        var suffix = variant.Architecture switch
        {
            ArchitectureType.X86 => @"\.exe",
            ArchitectureType.Arm64 => @"-arm64\.exe",
            _ => @"-x64\.exe"
        };

        var m = Regex.Match(html, $@"a/(7z(\d+){suffix})", RegexOptions.IgnoreCase);
        if (!m.Success)
            throw new InvalidOperationException("Could not parse official 7-Zip download link.");

        var file = m.Groups[1].Value;
        var rawVer = m.Groups[2].Value;
        var ver = rawVer.Length == 4 ? $"{rawVer[..2]}.{rawVer[2..]}" : rawVer;

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = $"https://www.7-zip.org/a/{file}",
            FileName = file,
            Version = ver,
            OfficialManualPageUrl = "https://www.7-zip.org/download.html"
        };
    }
}

public sealed class VlcOfficialAdapter : ISourceAdapter
{
    public string AdapterKey => "VlcOfficial";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        var folder = variant.Architecture == ArchitectureType.X86 ? "win32" : "win64";
        var baseUrl = $"https://get.videolan.org/vlc/last/{folder}/";
        var html = await httpClient.GetStringAsync(baseUrl, ct).ConfigureAwait(false);
        var m = Regex.Match(html, $@"href=""(vlc-([\d\.]+)-{folder}\.exe)""", RegexOptions.IgnoreCase);
        if (!m.Success)
        {
            return new ResolvedDownloadAsset
            {
                CanAutoDownload = false,
                OfficialManualPageUrl = manifest.Source.OfficialPageUrl,
                GuidanceMessage = "Unable to parse VLC mirror listing. Visit videolan.org and import locally."
            };
        }

        var fileName = m.Groups[1].Value;
        var ver = m.Groups[2].Value;
        string? sha256 = null;
        try
        {
            var shaText = await httpClient.GetStringAsync($"{baseUrl}{fileName}.sha256", ct).ConfigureAwait(false);
            var sm = Regex.Match(shaText, @"\b([a-fA-F0-9]{64})\b");
            if (sm.Success) sha256 = sm.Groups[1].Value.ToLowerInvariant();
        }
        catch { }

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = $"{baseUrl}{fileName}",
            FileName = fileName,
            Version = ver,
            AuthoritativeSha256 = sha256,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl
        };
    }
}

public sealed class SumatraPdfOfficialAdapter : ISourceAdapter
{
    public string AdapterKey => "SumatraPdfOfficial";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        var html = await httpClient.GetStringAsync("https://www.sumatrapdfreader.org/download-free-pdf-viewer", ct).ConfigureAwait(false);
        bool portable = variant.VariantId.Contains("portable", StringComparison.OrdinalIgnoreCase);
        var pattern = portable
            ? @"dl/rel/([\d\.]+)/SumatraPDF-[\d\.]+-64\.zip"
            : @"dl/rel/([\d\.]+)/SumatraPDF-[\d\.]+-64-install\.exe";

        var m = Regex.Match(html, pattern, RegexOptions.IgnoreCase);
        if (!m.Success)
        {
            return new ResolvedDownloadAsset
            {
                CanAutoDownload = false,
                OfficialManualPageUrl = manifest.Source.OfficialPageUrl,
                GuidanceMessage = "Download SumatraPDF directly from sumatrapdfreader.org and import locally."
            };
        }

        var rel = m.Value;
        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = $"https://www.sumatrapdfreader.org/{rel}",
            FileName = Path.GetFileName(rel),
            Version = m.Groups[1].Value,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl
        };
    }
}

public sealed class LibreOfficeOfficialAdapter : ISourceAdapter
{
    public string AdapterKey => "LibreOfficeOfficial";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        var indexHtml = await httpClient.GetStringAsync("https://download.documentfoundation.org/libreoffice/stable/", ct).ConfigureAwait(false);
        var versions = Regex.Matches(indexHtml, @"href=""(\d+\.\d+\.\d+)/""")
            .Select(m => m.Groups[1].Value)
            .OrderByDescending(v => Version.TryParse(v, out var parsed) ? parsed : new Version(0, 0))
            .ToList();

        if (versions.Count == 0)
            return new ResolvedDownloadAsset { CanAutoDownload = false, OfficialManualPageUrl = manifest.Source.OfficialPageUrl };

        var latest = versions[0];
        var arch = variant.Architecture == ArchitectureType.X86 ? "x86" : "x86_64";
        var file = $"LibreOffice_{latest}_Win_{arch}.msi";
        var url = $"https://download.documentfoundation.org/libreoffice/stable/{latest}/win/{arch}/{file}";

        string? sha256 = null;
        try
        {
            var shaTxt = await httpClient.GetStringAsync($"{url}.sha256", ct).ConfigureAwait(false);
            var sm = Regex.Match(shaTxt, @"\b([a-fA-F0-9]{64})\b");
            if (sm.Success) sha256 = sm.Groups[1].Value.ToLowerInvariant();
        }
        catch { }

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = url,
            FileName = file,
            Version = latest,
            AuthoritativeSha256 = sha256,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl
        };
    }
}

public sealed class VoidtoolsEverythingAdapter : ISourceAdapter
{
    public string AdapterKey => "VoidtoolsEverything";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        var html = await httpClient.GetStringAsync("https://www.voidtools.com/downloads/", ct).ConfigureAwait(false);
        var suffix = variant.Architecture == ArchitectureType.X86 ? "x86-Setup.exe" : "x64-Setup.exe";
        var m = Regex.Match(html, $@"href=""(/Everything-([\d\.]+)\.{Regex.Escape(suffix)})""", RegexOptions.IgnoreCase);
        if (!m.Success)
            return new ResolvedDownloadAsset { CanAutoDownload = false, OfficialManualPageUrl = manifest.Source.OfficialPageUrl };

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = $"https://www.voidtools.com{m.Groups[1].Value}",
            FileName = Path.GetFileName(m.Groups[1].Value),
            Version = m.Groups[2].Value,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl
        };
    }
}

public sealed class DotNetRuntimeOfficialAdapter : ISourceAdapter
{
    public string AdapterKey => "DotNetRuntimeOfficial";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        var channel = manifest.Source.AdapterParameter ?? "8.0";
        var json = await httpClient.GetStringAsync($"https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/{channel}/releases.json", ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        var latestRelease = doc.RootElement.GetProperty("releases")[0];
        var desktop = latestRelease.GetProperty("windowsdesktop");
        var ver = desktop.GetProperty("version").GetString() ?? channel;
        var rid = variant.Architecture switch
        {
            ArchitectureType.X86 => "win-x86",
            ArchitectureType.Arm64 => "win-arm64",
            _ => "win-x64"
        };

        foreach (var file in desktop.GetProperty("files").EnumerateArray())
        {
            var name = file.GetProperty("name").GetString() ?? "";
            var fileRid = file.TryGetProperty("rid", out var ridProp) ? ridProp.GetString() : "";
            if (fileRid == rid && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                return new ResolvedDownloadAsset
                {
                    CanAutoDownload = true,
                    DownloadUrl = file.GetProperty("url").GetString(),
                    FileName = name,
                    Version = ver,
                    OfficialManualPageUrl = manifest.Source.OfficialPageUrl
                };
            }
        }

        return new ResolvedDownloadAsset { CanAutoDownload = false, OfficialManualPageUrl = manifest.Source.OfficialPageUrl };
    }
}

public sealed class MicrosoftEdgeEnterpriseAdapter : ISourceAdapter
{
    public string AdapterKey => "MicrosoftEdgeEnterprise";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        var json = await httpClient.GetStringAsync("https://edgeupdates.microsoft.com/api/products?view=enterprise", ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        var archName = variant.Architecture switch
        {
            ArchitectureType.X86 => "x86",
            ArchitectureType.Arm64 => "arm64",
            _ => "x64"
        };

        foreach (var product in doc.RootElement.EnumerateArray())
        {
            if (product.GetProperty("Product").GetString() != "Stable") continue;
            foreach (var rel in product.GetProperty("Releases").EnumerateArray())
            {
                if (rel.GetProperty("Platform").GetString() == "Windows" &&
                    rel.GetProperty("Architecture").GetString() == archName)
                {
                    var ver = rel.GetProperty("ProductVersion").GetString() ?? "Latest";
                    foreach (var art in rel.GetProperty("Artifacts").EnumerateArray())
                    {
                        if (art.GetProperty("ArtifactName").GetString()?.Equals("msi", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            var url = art.GetProperty("Location").GetString()!;
                            var sha = art.TryGetProperty("Hash", out var h) ? h.GetString() : null;
                            var sz = art.TryGetProperty("SizeInBytes", out var s) ? s.GetInt64() : (long?)null;
                            return new ResolvedDownloadAsset
                            {
                                CanAutoDownload = true,
                                DownloadUrl = url,
                                FileName = $"MicrosoftEdgeEnterprise-{ver}-{archName}.msi",
                                Version = ver,
                                ExpectedSizeBytes = sz,
                                AuthoritativeSha256 = sha?.ToLowerInvariant(),
                                OfficialManualPageUrl = manifest.Source.OfficialPageUrl
                            };
                        }
                    }
                }
            }
        }

        return new ResolvedDownloadAsset { CanAutoDownload = false, OfficialManualPageUrl = manifest.Source.OfficialPageUrl };
    }
}

public sealed class MicrosoftOdtAdapter : ISourceAdapter
{
    public string AdapterKey => "MicrosoftOdt";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        // Resolve the official Office Deployment Tool link from Microsoft Download Center id=49117
        var html = await httpClient.GetStringAsync("https://www.microsoft.com/en-us/download/details.aspx?id=49117", ct).ConfigureAwait(false);
        var m = Regex.Match(html, @"https://download\.microsoft\.com/download/[^\s""'<>]+officedeploymenttool[^\s""'<>]+\.exe", RegexOptions.IgnoreCase);
        if (!m.Success)
        {
            return new ResolvedDownloadAsset
            {
                CanAutoDownload = false,
                OfficialManualPageUrl = "https://www.microsoft.com/en-us/download/details.aspx?id=49117",
                GuidanceMessage = "Download Microsoft Office Deployment Tool (ODT) from Microsoft Download Center (ID 49117) or use the Office Deployment tab to generate XML & download offline media."
            };
        }

        var url = m.Value;
        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = url,
            FileName = Path.GetFileName(new Uri(url).LocalPath),
            Version = manifest.Version,
            OfficialManualPageUrl = "https://www.microsoft.com/en-us/download/details.aspx?id=49117",
            GuidanceMessage = "After downloading ODT, use the Office Deployment Builder to generate configuration.xml and pull the full local offline Office source to your external drive."
        };
    }
}

public sealed class OfficialWebManualAdapter : ISourceAdapter
{
    public string AdapterKey { get; }

    public OfficialWebManualAdapter(string key = "OfficialWebManual")
    {
        AdapterKey = key;
    }

    public Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        return Task.FromResult(new ResolvedDownloadAsset
        {
            CanAutoDownload = false,
            Version = manifest.Version,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl,
            GuidanceMessage = manifest.Source.ImportGuidance ??
                $"Publisher requires downloading directly from {manifest.Source.OfficialPageUrl}. Download the official offline package and use 'Import Local Installer' to store and verify it in Nepi Deploy."
        });
    }
}
