using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using NepiDeploy.Core;
using NepiDeploy.Core.Models;

namespace NepiDeploy.Download.Adapters;

internal static class AdapterHttpHelpers
{
    public const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36";

    public const string DirectBotUserAgent = "NepiDeploy/1.1";

    public static void ApplyGitHubHeaders(HttpRequestMessage req)
    {
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        req.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
        var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN")
                    ?? Environment.GetEnvironmentVariable("GH_TOKEN");
        if (!string.IsNullOrWhiteSpace(token))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
        }
    }

    public static async Task<string> GetStringWithBrowserUaAsync(HttpClient httpClient, string url, CancellationToken ct, string? referer = null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.TryAddWithoutValidation("User-Agent", BrowserUserAgent);
        req.Headers.Accept.ParseAdd("text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
        if (!string.IsNullOrWhiteSpace(referer) && Uri.TryCreate(referer, UriKind.Absolute, out var refUri))
            req.Headers.Referrer = refUri;

        using var resp = await httpClient.SendAsync(req, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
    }

    public static HttpClient CreateNoRedirectClient(int timeoutSeconds = 30)
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        return new HttpClient(handler, disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(timeoutSeconds)
        };
    }

    public static string ExtractSafeFileNameFromUrl(string url, string fallback)
    {
        try
        {
            var uri = new Uri(url);
            var seg = Uri.UnescapeDataString(Path.GetFileName(uri.AbsolutePath));
            if (string.Equals(seg, "download", StringComparison.OrdinalIgnoreCase))
            {
                var parts = uri.AbsolutePath.Trim('/').Split('/');
                if (parts.Length >= 2)
                    seg = Uri.UnescapeDataString(parts[^2]);
            }
            if (!string.IsNullOrWhiteSpace(seg) && seg.Contains('.'))
                return seg;
        }
        catch { }
        return fallback;
    }

    public static int CompareVersionStrings(string a, string b)
    {
        var pa = ParseNumericSegments(a);
        var pb = ParseNumericSegments(b);
        int max = Math.Max(pa.Length, pb.Length);
        for (int i = 0; i < max; i++)
        {
            long va = i < pa.Length ? pa[i] : 0;
            long vb = i < pb.Length ? pb[i] : 0;
            int cmp = va.CompareTo(vb);
            if (cmp != 0) return cmp;
        }
        return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
    }

    private static long[] ParseNumericSegments(string v)
    {
        return Regex.Matches(v, @"\d+")
            .Select(m => long.TryParse(m.Value, out var n) ? n : 0L)
            .ToArray();
    }
}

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
            fileName = AdapterHttpHelpers.ExtractSafeFileNameFromUrl(url, $"{manifest.Id}-{variant.VariantId}.exe");
        }

        string? ua = string.Equals(manifest.Source.AdapterParameter, "browser-ua", StringComparison.OrdinalIgnoreCase)
            ? AdapterHttpHelpers.BrowserUserAgent
            : null;

        return Task.FromResult(new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = url,
            FileName = fileName,
            Version = manifest.Version,
            ExpectedSizeBytes = variant.ExpectedFileSizeBytes > 0 ? variant.ExpectedFileSizeBytes : null,
            AuthoritativeSha256 = variant.ExpectedSha256,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl,
            CustomUserAgent = ua
        });
    }
}

public sealed class GitHubReleaseAdapter : ISourceAdapter
{
    private static readonly string[] IgnoredAssetSuffixes =
    {
        ".sha256", ".sha512", ".sha1", ".md5", ".sig", ".asc", ".txt", ".blockmap", ".yml", ".yaml", ".json", ".minisig"
    };

    public string AdapterKey => "GitHubRelease";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(manifest.Source.GitHubOwner) || string.IsNullOrWhiteSpace(manifest.Source.GitHubRepo))
            throw new InvalidOperationException($"GitHub repository not configured for {manifest.Id}.");

        var owner = manifest.Source.GitHubOwner;
        var repo = manifest.Source.GitHubRepo;
        var apiUrl = $"https://api.github.com/repos/{owner}/{repo}/releases/latest";

        using var req = new HttpRequestMessage(HttpMethod.Get, apiUrl);
        AdapterHttpHelpers.ApplyGitHubHeaders(req);
        using var resp = await httpClient.SendAsync(req, ct).ConfigureAwait(false);

        if (resp.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
        {
            // Fallback to official GitHub web release HTML (no API rate limit)
            return await ResolveViaGitHubWebFallbackAsync(manifest, variant, httpClient, ct).ConfigureAwait(false);
        }

        resp.EnsureSuccessStatusCode();

        await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
        var root = doc.RootElement;

        var tag = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() ?? "latest" : "latest";
        var published = root.TryGetProperty("published_at", out var pubProp) ? pubProp.GetString() : null;
        var changelog = root.TryGetProperty("body", out var bodyProp) ? bodyProp.GetString() : null;

        var allAssets = new List<(string Name, string Url, long Size)>();
        string? checksumAssetUrl = null;

        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString() ?? string.Empty;
                var url = asset.GetProperty("browser_download_url").GetString() ?? string.Empty;
                var size = asset.TryGetProperty("size", out var szProp) ? szProp.GetInt64() : 0L;
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url)) continue;

                allAssets.Add((name, url, size));

                if (checksumAssetUrl == null &&
                    ((!string.IsNullOrWhiteSpace(manifest.Source.GitHubChecksumPattern) &&
                      Regex.IsMatch(name, manifest.Source.GitHubChecksumPattern, RegexOptions.IgnoreCase)) ||
                     name.Contains("sha256", StringComparison.OrdinalIgnoreCase) ||
                     name.Contains("checksum", StringComparison.OrdinalIgnoreCase)))
                {
                    checksumAssetUrl = url;
                }
            }
        }

        var pattern = variant.GitHubAssetPatternOverride ?? manifest.Source.GitHubAssetPattern ?? @"\.(exe|msi|zip|msixbundle|iso)$";
        var picked = SelectBestAsset(allAssets, pattern, variant);

        if (picked == null)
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

        string? sha256 = ExtractSha256FromText(changelog, picked.Value.Name);
        if (sha256 == null && !string.IsNullOrWhiteSpace(checksumAssetUrl))
        {
            try
            {
                var checksumText = await httpClient.GetStringAsync(checksumAssetUrl, ct).ConfigureAwait(false);
                sha256 = ExtractSha256FromText(checksumText, picked.Value.Name);
            }
            catch
            {
                // Optional checksum asset failed; proceed cleanly
            }
        }

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = picked.Value.Url,
            FileName = picked.Value.Name,
            Version = tag,
            ExpectedSizeBytes = picked.Value.Size > 0 ? picked.Value.Size : null,
            AuthoritativeSha256 = sha256,
            ReleaseDate = published,
            Changelog = changelog,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl
        };
    }

    private static async Task<ResolvedDownloadAsset> ResolveViaGitHubWebFallbackAsync(
        PackageManifest manifest, PackageVariant variant, HttpClient httpClient, CancellationToken ct)
    {
        var owner = manifest.Source.GitHubOwner!;
        var repo = manifest.Source.GitHubRepo!;

        using var noRedirect = AdapterHttpHelpers.CreateNoRedirectClient();
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://github.com/{owner}/{repo}/releases/latest");
        req.Headers.TryAddWithoutValidation("User-Agent", AdapterHttpHelpers.BrowserUserAgent);
        using var resp = await noRedirect.SendAsync(req, ct).ConfigureAwait(false);

        string? tag = null;
        if (resp.Headers.Location != null)
        {
            var loc = resp.Headers.Location.ToString();
            var m = Regex.Match(loc, @"/releases/tag/([^/?#]+)");
            if (m.Success) tag = Uri.UnescapeDataString(m.Groups[1].Value);
        }

        if (string.IsNullOrWhiteSpace(tag))
            throw new HttpRequestException($"GitHub API rate-limited and could not determine latest release tag for {owner}/{repo}.");

        var expandedUrl = $"https://github.com/{owner}/{repo}/releases/expanded_assets/{Uri.EscapeDataString(tag)}";
        var html = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, expandedUrl, ct).ConfigureAwait(false);

        var assets = new List<(string Name, string Url, long Size)>();
        foreach (Match m in Regex.Matches(html, @"href=""(/[^""]+/releases/download/[^""]+)""", RegexOptions.IgnoreCase))
        {
            var rel = m.Groups[1].Value;
            var full = "https://github.com" + rel;
            var name = Uri.UnescapeDataString(Path.GetFileName(new Uri(full).AbsolutePath));
            if (!assets.Any(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                assets.Add((name, full, 0L));
        }

        var pattern = variant.GitHubAssetPatternOverride ?? manifest.Source.GitHubAssetPattern ?? @"\.(exe|msi|zip|msixbundle|iso)$";
        var picked = SelectBestAsset(assets, pattern, variant);
        if (picked == null)
        {
            return new ResolvedDownloadAsset
            {
                CanAutoDownload = false,
                Version = tag,
                OfficialManualPageUrl = manifest.Source.OfficialPageUrl,
                GuidanceMessage = $"Latest release ({tag}) found on GitHub, but no asset matched pattern '{pattern}'."
            };
        }

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = picked.Value.Url,
            FileName = picked.Value.Name,
            Version = tag,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl
        };
    }

    private static (string Name, string Url, long Size)? SelectBestAsset(
        List<(string Name, string Url, long Size)> allAssets,
        string pattern,
        PackageVariant variant)
    {
        var regex = new Regex(pattern, RegexOptions.IgnoreCase);
        var candidates = allAssets
            .Where(a => !IgnoredAssetSuffixes.Any(s => a.Name.EndsWith(s, StringComparison.OrdinalIgnoreCase)))
            .Where(a => regex.IsMatch(a.Name))
            .ToList();

        if (candidates.Count == 0)
            return null;

        if (candidates.Count == 1)
            return candidates[0];

        // Prefer assets whose filename matches the requested architecture & variant intent
        int Score((string Name, string Url, long Size) asset)
        {
            var n = asset.Name.ToLowerInvariant();
            int score = 0;

            bool wantsPortable = variant.VariantId.Contains("portable", StringComparison.OrdinalIgnoreCase);
            if (wantsPortable && n.Contains("portable")) score += 40;
            if (!wantsPortable && (n.Contains("setup") || n.Contains("installer"))) score += 30;
            if (!wantsPortable && n.Contains("portable")) score -= 25;

            switch (variant.Architecture)
            {
                case ArchitectureType.X64:
                    if (n.Contains("x64") || n.Contains("amd64") || n.Contains("win64") || n.Contains("64bit")) score += 50;
                    if (n.Contains("arm64") || n.Contains("aarch64") || n.Contains("x86") || n.Contains("win32")) score -= 40;
                    break;
                case ArchitectureType.X86:
                    if (n.Contains("x86") || n.Contains("win32") || n.Contains("32bit")) score += 50;
                    if (n.Contains("x64") || n.Contains("arm64")) score -= 40;
                    break;
                case ArchitectureType.Arm64:
                    if (n.Contains("arm64") || n.Contains("aarch64")) score += 50;
                    if (n.Contains("x64") || n.Contains("x86")) score -= 40;
                    break;
            }

            if (n.Contains("debug") || n.Contains("symbols") || n.Contains("pdb")) score -= 100;
            return score;
        }

        return candidates.OrderByDescending(Score).First();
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

/// <summary>
/// Resolves official CrystalDiskInfo and CrystalDiskMark packages directly from crystalmark.info
/// (version parsing + official redirect.php -> SourceForge direct mirror URL).
/// Supports Standard Edition Portable ZIP and Installer EXE as separate variants.
/// </summary>
public sealed class CrystalMarkOfficialAdapter : ISourceAdapter
{
    public string AdapterKey => "CrystalMarkOfficial";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        var baseProduct = (manifest.Source.AdapterParameter ?? "CrystalDiskInfo").Trim();
        bool isInstaller = variant.VariantId.Contains("installer", StringComparison.OrdinalIgnoreCase)
                        || variant.VariantId.Contains("setup", StringComparison.OrdinalIgnoreCase);

        var productParam = isInstaller ? $"{baseProduct}Installer" : baseProduct;

        // 1. Detect current official version from crystalmark.info/en/download/
        string version = "Latest";
        try
        {
            var downloadPageHtml = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(
                httpClient, "https://crystalmark.info/en/download/", ct).ConfigureAwait(false);
            var vm = Regex.Match(downloadPageHtml, $@"{Regex.Escape(baseProduct)}\s+([\d\.]+)", RegexOptions.IgnoreCase);
            if (vm.Success) version = vm.Groups[1].Value;
        }
        catch
        {
            // Continue — version can also be extracted from the resolved SourceForge URL path
        }

        // 2. Follow official CrystalMark redirect chain without auto-following into HTML ad wrappers
        var redirectUrl = $"https://crystalmark.info/redirect.php?product={Uri.EscapeDataString(productParam)}";
        using var noRedirect = AdapterHttpHelpers.CreateNoRedirectClient();
        using var req = new HttpRequestMessage(HttpMethod.Get, redirectUrl);
        req.Headers.TryAddWithoutValidation("User-Agent", AdapterHttpHelpers.BrowserUserAgent);
        req.Headers.Referrer = new Uri("https://crystalmark.info/en/download/");

        using var resp = await noRedirect.SendAsync(req, ct).ConfigureAwait(false);
        string? location = resp.Headers.Location?.ToString();

        if (string.IsNullOrWhiteSpace(location))
        {
            throw new HttpRequestException($"CrystalMark redirect endpoint did not return a Location header for '{productParam}' (HTTP {(int)resp.StatusCode}).");
        }

        string targetUrl = location;
        // CrystalMark redirects to ad_redirect.php?url=<encoded-sourceforge-download-url>
        var urlParamMatch = Regex.Match(location, @"[?&]url=([^&]+)", RegexOptions.IgnoreCase);
        if (urlParamMatch.Success)
        {
            targetUrl = Uri.UnescapeDataString(urlParamMatch.Groups[1].Value);
        }
        else if (!Uri.TryCreate(location, UriKind.Absolute, out _))
        {
            targetUrl = new Uri(new Uri("https://crystalmark.info/"), location).ToString();
        }

        var fileName = AdapterHttpHelpers.ExtractSafeFileNameFromUrl(
            targetUrl,
            isInstaller ? $"{baseProduct}.exe" : $"{baseProduct}.zip");

        if (version == "Latest")
        {
            var fnVer = Regex.Match(fileName, @"(\d+)_(\d+)_(\d+)");
            if (fnVer.Success)
                version = $"{fnVer.Groups[1].Value}.{fnVer.Groups[2].Value}.{fnVer.Groups[3].Value}";
        }

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = targetUrl,
            FileName = fileName,
            Version = version,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl,
            // SourceForge serves a clean 302 -> binary stream for non-browser User-Agents (avoids HTML countdown page)
            CustomUserAgent = AdapterHttpHelpers.DirectBotUserAgent
        };
    }
}

/// <summary>
/// Resolves TechPowerUp GPU-Z directly from the official download page, extracting the latest
/// Standard Version executable, published SHA-256 hash, and official mirror CDN redirect URL.
/// </summary>
public sealed class TechPowerUpGpuZAdapter : ISourceAdapter
{
    private const string OfficialDownloadPage = "https://www.techpowerup.com/download/techpowerup-gpu-z/";

    public string AdapterKey => "TechPowerUpGpuZ";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        // Step 1: Fetch official GPU-Z download page to read latest Standard Version, SHA-256, and download ID
        var html = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, OfficialDownloadPage, ct).ConfigureAwait(false);

        var fileMatch = Regex.Match(html, @"GPU-Z\.([\d\.]+)\.exe", RegexOptions.IgnoreCase);
        if (!fileMatch.Success)
            throw new InvalidOperationException("Could not parse latest GPU-Z filename from techpowerup.com.");

        var fileName = fileMatch.Value;
        var version = fileMatch.Groups[1].Value;

        // Extract published SHA-256 hash near the matched standard release entry (TechPowerUp renders "SHA256:")
        string? sha256 = null;
        int searchStart = Math.Max(0, fileMatch.Index);
        string window = html.Substring(searchStart, Math.Min(3500, html.Length - searchStart));
        var shaMatch = Regex.Match(window, @"SHA-?256\s*:\s*(?:<[^>]+>\s*)*([a-fA-F0-9]{64})", RegexOptions.IgnoreCase);
        if (shaMatch.Success)
            sha256 = shaMatch.Groups[1].Value.ToLowerInvariant();

        var idMatch = Regex.Match(window, @"name=""id""\s+value=""(\d+)""", RegexOptions.IgnoreCase);
        if (!idMatch.Success)
            idMatch = Regex.Match(html, @"name=""id""\s+value=""(\d+)""", RegexOptions.IgnoreCase);
        if (!idMatch.Success)
            throw new InvalidOperationException("Could not locate GPU-Z download form ID on techpowerup.com.");

        var fileId = idMatch.Groups[1].Value;

        // Step 2: Request official mirror server list via POST id=<fileId>
        using var mirrorReq = new HttpRequestMessage(HttpMethod.Post, OfficialDownloadPage)
        {
            Content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("id", fileId) })
        };
        mirrorReq.Headers.TryAddWithoutValidation("User-Agent", AdapterHttpHelpers.BrowserUserAgent);
        mirrorReq.Headers.Referrer = new Uri(OfficialDownloadPage);

        using var mirrorResp = await httpClient.SendAsync(mirrorReq, ct).ConfigureAwait(false);
        mirrorResp.EnsureSuccessStatusCode();
        var mirrorHtml = await mirrorResp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

        var serverMatch = Regex.Match(mirrorHtml, @"name=""server_id""\s+value=""(\d+)""", RegexOptions.IgnoreCase);
        if (!serverMatch.Success)
            throw new InvalidOperationException("Could not locate an available TechPowerUp download mirror.");

        var serverId = serverMatch.Groups[1].Value;

        // Step 3: POST id + server_id without auto-redirect to capture the temporary CDN download URL
        using var noRedirect = AdapterHttpHelpers.CreateNoRedirectClient();
        using var dlReq = new HttpRequestMessage(HttpMethod.Post, OfficialDownloadPage)
        {
            Content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("id", fileId),
                new KeyValuePair<string, string>("server_id", serverId)
            })
        };
        dlReq.Headers.TryAddWithoutValidation("User-Agent", AdapterHttpHelpers.BrowserUserAgent);
        dlReq.Headers.Referrer = new Uri(OfficialDownloadPage);

        using var dlResp = await noRedirect.SendAsync(dlReq, ct).ConfigureAwait(false);
        var cdnUrl = dlResp.Headers.Location?.ToString();
        if (string.IsNullOrWhiteSpace(cdnUrl))
            throw new HttpRequestException($"TechPowerUp mirror did not return a download redirect URL (HTTP {(int)dlResp.StatusCode}).");

        if (!Uri.TryCreate(cdnUrl, UriKind.Absolute, out _))
            cdnUrl = new Uri(new Uri("https://www.techpowerup.com/"), cdnUrl).ToString();

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = cdnUrl,
            FileName = fileName,
            Version = version,
            AuthoritativeSha256 = sha256,
            OfficialManualPageUrl = OfficialDownloadPage,
            CustomUserAgent = AdapterHttpHelpers.BrowserUserAgent,
            RefererUrl = OfficialDownloadPage
        };
    }
}

/// <summary>
/// Resolves official FurMark 2 Windows x64 ZIP and Installer packages from geeks3d.com/furmark/downloads/,
/// inspecting official /dl/show/ and /dl/get/ endpoints, with fallback to Microsoft winget-pkgs.
/// </summary>
public sealed class FurMarkOfficialAdapter : ISourceAdapter
{
    private const string DownloadsIndexUrl = "https://geeks3d.com/furmark/downloads/";

    public string AdapterKey => "FurMarkOfficial";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        bool wantInstaller = variant.VariantId.Contains("installer", StringComparison.OrdinalIgnoreCase)
                          || variant.VariantId.Contains("setup", StringComparison.OrdinalIgnoreCase);

        try
        {
            var indexHtml = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, DownloadsIndexUrl, ct).ConfigureAwait(false);

            // Locate latest FurMark 2 release post URL
            var postMatch = Regex.Match(
                indexHtml,
                @"https?://(?:www\.)?geeks3d\.com/\d{8}/furmark-2[^\s""'<>]+",
                RegexOptions.IgnoreCase);

            if (postMatch.Success)
            {
                var postUrl = postMatch.Value;
                var postHtml = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, postUrl, ct, DownloadsIndexUrl).ConfigureAwait(false);

                string version = "2.x";
                var verMatch = Regex.Match(postHtml, @"FurMark\s+(2\.\d+(?:\.\d+)?(?:\.\d+)?)", RegexOptions.IgnoreCase);
                if (verMatch.Success)
                    version = verMatch.Groups[1].Value;

                var dlIds = Regex.Matches(postHtml, @"/dl/show/(\d+)", RegexOptions.IgnoreCase)
                    .Select(m => m.Groups[1].Value)
                    .Distinct()
                    .Take(6)
                    .ToList();

                string? bestUrl = null;
                string? bestFileName = null;
                long? bestSize = null;

                foreach (var id in dlIds)
                {
                    var showUrl = $"https://www.geeks3d.com/dl/show/{id}";
                    var getUrl = $"https://www.geeks3d.com/dl/get/{id}";

                    // Inspect /dl/show/<id> page to identify exact filename (e.g., win64 vs win32 vs linux, zip vs setup exe)
                    string? showName = null;
                    try
                    {
                        var showHtml = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, showUrl, ct, postUrl).ConfigureAwait(false);
                        var fnMatch = Regex.Match(showHtml, @"FurMark[_-][^\s""'<>\\]+\.(?:zip|exe)", RegexOptions.IgnoreCase);
                        if (fnMatch.Success) showName = fnMatch.Value;
                    }
                    catch { }

                    if (showName != null)
                    {
                        var lower = showName.ToLowerInvariant();
                        if (lower.Contains("linux") || lower.Contains("rpi") || lower.Contains("macos") || lower.Contains("win32"))
                            continue;

                        bool isExe = lower.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
                        bool isZip = lower.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
                        if ((wantInstaller && isExe) || (!wantInstaller && isZip))
                        {
                            bestUrl = getUrl;
                            bestFileName = showName;
                            var fnVer = Regex.Match(showName, @"FurMark[_-](2\.[\d\.]+)", RegexOptions.IgnoreCase);
                            if (fnVer.Success) version = fnVer.Groups[1].Value;
                            break;
                        }
                    }

                    // Fallback: inspect HEAD Content-Type / Content-Disposition on /dl/get/<id>
                    using var headReq = new HttpRequestMessage(HttpMethod.Head, getUrl);
                    headReq.Headers.TryAddWithoutValidation("User-Agent", AdapterHttpHelpers.BrowserUserAgent);
                    headReq.Headers.Referrer = new Uri(showUrl);
                    using var headResp = await httpClient.SendAsync(headReq, ct).ConfigureAwait(false);
                    if (!headResp.IsSuccessStatusCode) continue;

                    var ctType = headResp.Content.Headers.ContentType?.MediaType ?? string.Empty;
                    var cdFile = headResp.Content.Headers.ContentDisposition?.FileNameStar
                              ?? headResp.Content.Headers.ContentDisposition?.FileName?.Trim('"');
                    var len = headResp.Content.Headers.ContentLength;

                    if (cdFile != null && (cdFile.Contains("win32", StringComparison.OrdinalIgnoreCase) || cdFile.Contains("linux", StringComparison.OrdinalIgnoreCase)))
                        continue;

                    bool headIsZip = ctType.Contains("zip", StringComparison.OrdinalIgnoreCase)
                                  || (cdFile?.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ?? false);
                    bool headIsExe = ctType.Contains("msdos", StringComparison.OrdinalIgnoreCase)
                                  || ctType.Contains("msdownload", StringComparison.OrdinalIgnoreCase)
                                  || (cdFile?.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ?? false);

                    if ((wantInstaller && headIsExe) || (!wantInstaller && headIsZip))
                    {
                        bestUrl = getUrl;
                        bestFileName = cdFile ?? (wantInstaller ? $"FurMark_{version}_win64_setup.exe" : $"FurMark_{version}_win64.zip");
                        bestSize = len;
                        break;
                    }
                }

                if (!string.IsNullOrWhiteSpace(bestUrl) && !string.IsNullOrWhiteSpace(bestFileName))
                {
                    return new ResolvedDownloadAsset
                    {
                        CanAutoDownload = true,
                        DownloadUrl = bestUrl,
                        FileName = bestFileName,
                        Version = version,
                        ExpectedSizeBytes = bestSize,
                        OfficialManualPageUrl = "https://geeks3d.com/furmark/",
                        CustomUserAgent = AdapterHttpHelpers.BrowserUserAgent,
                        RefererUrl = postUrl
                    };
                }
            }
        }
        catch
        {
            // Fall through to official WingetManifest fallback
        }

        // Secondary fallback: Microsoft winget-pkgs Geeks3D/FurMark/2 manifest
        var winget = new WingetManifestAdapter();
        var fallbackManifest = new PackageManifest
        {
            Id = manifest.Id,
            Name = manifest.Name,
            Version = manifest.Version,
            Source = new SourceSpec
            {
                Adapter = "WingetManifest",
                OfficialPageUrl = manifest.Source.OfficialPageUrl,
                AdapterParameter = "manifests/g/Geeks3D/FurMark/2"
            }
        };
        return await winget.ResolveAsync(fallbackManifest, variant, language, httpClient, ct).ConfigureAwait(false);
    }
}

/// <summary>
/// Resolves official PassMark MemTest86 UEFI bootable USB ZIP (v11.x) and official Legacy BIOS V4 ZIPs
/// directly from memtest86.com. Always stored as bootable diagnostic media (never auto-written to USB).
/// </summary>
public sealed class MemTest86OfficialAdapter : ISourceAdapter
{
    private const string OfficialDownloadPage = "https://www.memtest86.com/download.htm";

    public string AdapterKey => "MemTest86Official";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        if (variant.VariantId.Equals("bios-v4-iso", StringComparison.OrdinalIgnoreCase))
        {
            return new ResolvedDownloadAsset
            {
                CanAutoDownload = true,
                DownloadUrl = "https://www.memtest86.com/downloads/memtest86-4.3.7-iso.zip",
                FileName = "memtest86-4.3.7-iso.zip",
                Version = "4.3.7 (Legacy BIOS)",
                OfficialManualPageUrl = OfficialDownloadPage,
                CustomUserAgent = AdapterHttpHelpers.BrowserUserAgent
            };
        }

        if (variant.VariantId.Equals("bios-v4-usb", StringComparison.OrdinalIgnoreCase))
        {
            return new ResolvedDownloadAsset
            {
                CanAutoDownload = true,
                DownloadUrl = "https://www.memtest86.com/downloads/memtest86-4.3.7-usb.img.zip",
                FileName = "memtest86-4.3.7-usb.img.zip",
                Version = "4.3.7 (Legacy BIOS)",
                OfficialManualPageUrl = OfficialDownloadPage,
                CustomUserAgent = AdapterHttpHelpers.BrowserUserAgent
            };
        }

        string version = "11.x (UEFI)";
        try
        {
            var html = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, OfficialDownloadPage, ct).ConfigureAwait(false);
            var vm = Regex.Match(html, @"Version\s+(1\d\.\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
            if (vm.Success) version = vm.Groups[1].Value;
        }
        catch { }

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = "https://www.memtest86.com/downloads/memtest86-usb.zip",
            FileName = "memtest86-usb.zip",
            Version = version,
            OfficialManualPageUrl = OfficialDownloadPage,
            CustomUserAgent = AdapterHttpHelpers.BrowserUserAgent,
            RefererUrl = OfficialDownloadPage
        };
    }
}

/// <summary>
/// Resolves official open-source Memtest86+ bootable ISO ZIP from memtest.org.
/// </summary>
public sealed class Memtest86PlusOfficialAdapter : ISourceAdapter
{
    public string AdapterKey => "Memtest86PlusOfficial";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        var html = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, "https://www.memtest.org/", ct).ConfigureAwait(false);
        var m = Regex.Match(html, @"href=""(/download/v([\d\.]+)/(mt86plus_[\d\.]+_x86_64\.iso\.zip))""", RegexOptions.IgnoreCase);
        if (!m.Success)
            m = Regex.Match(html, @"href=""(/download/v([\d\.]+)/(mt86plus_[\d\.]+_64\.iso\.zip))""", RegexOptions.IgnoreCase);

        if (!m.Success)
            throw new InvalidOperationException("Could not parse latest Memtest86+ ISO ZIP link from memtest.org.");

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = $"https://www.memtest.org{m.Groups[1].Value}",
            FileName = m.Groups[3].Value,
            Version = m.Groups[2].Value,
            OfficialManualPageUrl = "https://www.memtest.org/",
            CustomUserAgent = AdapterHttpHelpers.BrowserUserAgent
        };
    }
}

/// <summary>
/// Resolves official publisher download URLs and authoritative SHA-256 hashes from Microsoft's
/// official winget-pkgs repository (which strictly indexes official vendor CDN binaries).
/// </summary>
public sealed class WingetManifestAdapter : ISourceAdapter
{
    public string AdapterKey => "WingetManifest";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        var rawParam = variant.DownloadUrlOverride ?? manifest.Source.AdapterParameter;
        if (string.IsNullOrWhiteSpace(rawParam))
            throw new InvalidOperationException($"Winget manifest path not configured for {manifest.Id}.");

        var paramParts = rawParam.Split('|');
        var manifestPath = paramParts[0].Trim().Trim('/');
        var mode = paramParts.Length > 1 ? paramParts[1].Trim() : string.Empty;

        // 1. Discover latest non-beta version directory
        var versionDirs = await GetVersionDirectoriesAsync(manifestPath, httpClient, ct).ConfigureAwait(false);
        var latestVersion = versionDirs
            .Where(d => !d.Contains("beta", StringComparison.OrdinalIgnoreCase)
                     && !d.Contains("alpha", StringComparison.OrdinalIgnoreCase)
                     && !d.Contains("validation", StringComparison.OrdinalIgnoreCase)
                     && !d.Contains("canary", StringComparison.OrdinalIgnoreCase)
                     && Regex.IsMatch(d, @"^\d"))
            .OrderByDescending(d => d, Comparer<string>.Create(AdapterHttpHelpers.CompareVersionStrings))
            .FirstOrDefault();

        if (string.IsNullOrWhiteSpace(latestVersion))
            throw new InvalidOperationException($"No release version directory found in winget-pkgs at '{manifestPath}'.");

        // 2. Fetch *.installer.yaml (try direct raw.githubusercontent.com first to conserve GitHub API quota)
        var yaml = await FetchInstallerYamlAsync(manifestPath, latestVersion, httpClient, ct).ConfigureAwait(false);
        var entries = ParseWingetInstallerEntries(yaml);

        if (entries.Count == 0)
            throw new InvalidOperationException($"No installer URLs parsed from winget manifest '{manifestPath}/{latestVersion}'.");

        // Select best matching architecture entry
        var picked = SelectBestArchitectureEntry(entries, variant.Architecture);
        string url = picked.Url;
        string? sha256 = picked.Sha256;

        // Special mode for HWiNFO64 Portable ZIP (official sac.sk mirror serves hwi_XXX.zip alongside hwi_XXXx.exe / hwi_XXX.exe)
        if (string.Equals(mode, "hwinfo-portable-zip", StringComparison.OrdinalIgnoreCase) &&
            variant.VariantId.Contains("portable", StringComparison.OrdinalIgnoreCase))
        {
            var zipUrl = Regex.Replace(url, @"x?\.exe$", ".zip", RegexOptions.IgnoreCase);
            if (!zipUrl.Equals(url, StringComparison.OrdinalIgnoreCase))
            {
                url = zipUrl;
                sha256 = null; // Installer YAML SHA-256 is for the EXE, not the portable ZIP
            }
        }

        var fileName = AdapterHttpHelpers.ExtractSafeFileNameFromUrl(url, $"{manifest.Id}-{latestVersion}.exe");

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = url,
            FileName = fileName,
            Version = latestVersion,
            AuthoritativeSha256 = sha256,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl,
            CustomUserAgent = AdapterHttpHelpers.BrowserUserAgent
        };
    }

    private static async Task<List<string>> GetVersionDirectoriesAsync(string manifestPath, HttpClient httpClient, CancellationToken ct)
    {
        var apiUrl = $"https://api.github.com/repos/microsoft/winget-pkgs/contents/{manifestPath}";
        using var req = new HttpRequestMessage(HttpMethod.Get, apiUrl);
        AdapterHttpHelpers.ApplyGitHubHeaders(req);
        using var resp = await httpClient.SendAsync(req, ct).ConfigureAwait(false);

        if (resp.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
        {
            // Fallback to GitHub web directory tree HTML (no API rate limit)
            var treeUrl = $"https://github.com/microsoft/winget-pkgs/tree/master/{manifestPath}";
            var html = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, treeUrl, ct).ConfigureAwait(false);
            var escapedPath = Regex.Escape(manifestPath);
            return Regex.Matches(html, $@"""path""\s*:\s*""{escapedPath}/([^""/]+)""")
                .Select(m => m.Groups[1].Value)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        resp.EnsureSuccessStatusCode();
        await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);

        var dirs = new List<string>();
        if (doc.RootElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.TryGetProperty("type", out var t) && t.GetString() == "dir" &&
                    item.TryGetProperty("name", out var n) && !string.IsNullOrWhiteSpace(n.GetString()))
                {
                    dirs.Add(n.GetString()!);
                }
            }
        }
        return dirs;
    }

    private static async Task<string> FetchInstallerYamlAsync(string manifestPath, string version, HttpClient httpClient, CancellationToken ct)
    {
        // Derive standard winget filename: manifests/r/REALiX/HWiNFO -> REALiX.HWiNFO.installer.yaml
        var segs = manifestPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segs.Length >= 3 && segs[0].Equals("manifests", StringComparison.OrdinalIgnoreCase))
        {
            var pkgId = string.Join('.', segs.Skip(2));
            var rawUrl = $"https://raw.githubusercontent.com/microsoft/winget-pkgs/master/{manifestPath}/{Uri.EscapeDataString(version)}/{pkgId}.installer.yaml";
            using var rawResp = await httpClient.GetAsync(rawUrl, ct).ConfigureAwait(false);
            if (rawResp.IsSuccessStatusCode)
                return await rawResp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

            // Some legacy singleton manifests use <pkgId>.yaml directly
            var singletonUrl = $"https://raw.githubusercontent.com/microsoft/winget-pkgs/master/{manifestPath}/{Uri.EscapeDataString(version)}/{pkgId}.yaml";
            using var sResp = await httpClient.GetAsync(singletonUrl, ct).ConfigureAwait(false);
            if (sResp.IsSuccessStatusCode)
                return await sResp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        }

        // Fallback: list directory via GitHub API to find *installer.yaml
        var dirUrl = $"https://api.github.com/repos/microsoft/winget-pkgs/contents/{manifestPath}/{Uri.EscapeDataString(version)}";
        using var req = new HttpRequestMessage(HttpMethod.Get, dirUrl);
        AdapterHttpHelpers.ApplyGitHubHeaders(req);
        using var resp = await httpClient.SendAsync(req, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);

        string? dlUrl = null;
        foreach (var f in doc.RootElement.EnumerateArray())
        {
            var name = f.GetProperty("name").GetString() ?? "";
            if (name.EndsWith(".installer.yaml", StringComparison.OrdinalIgnoreCase))
            {
                dlUrl = f.GetProperty("download_url").GetString();
                break;
            }
        }
        if (string.IsNullOrWhiteSpace(dlUrl))
            throw new InvalidOperationException($"Installer YAML not found in '{manifestPath}/{version}'.");

        return await httpClient.GetStringAsync(dlUrl, ct).ConfigureAwait(false);
    }

    private sealed record WingetEntry(string Arch, string Url, string? Sha256, string? Locale);

    private static List<WingetEntry> ParseWingetInstallerEntries(string yaml)
    {
        var results = new List<WingetEntry>();
        string currentArch = "neutral";
        string? currentUrl = null;
        string? currentSha = null;
        string? currentLocale = null;

        void Flush()
        {
            if (!string.IsNullOrWhiteSpace(currentUrl))
            {
                results.Add(new WingetEntry(currentArch, currentUrl, currentSha, currentLocale));
            }
            currentUrl = null;
            currentSha = null;
            currentLocale = null;
        }

        foreach (var rawLine in yaml.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                if (currentUrl != null) Flush();
                line = line[2..].Trim();
            }

            if (line.StartsWith("Architecture:", StringComparison.OrdinalIgnoreCase))
            {
                currentArch = CleanYamlValue(line["Architecture:".Length..]);
            }
            else if (line.StartsWith("InstallerLocale:", StringComparison.OrdinalIgnoreCase))
            {
                currentLocale = CleanYamlValue(line["InstallerLocale:".Length..]);
            }
            else if (line.StartsWith("InstallerUrl:", StringComparison.OrdinalIgnoreCase))
            {
                currentUrl = CleanYamlValue(line["InstallerUrl:".Length..]);
            }
            else if (line.StartsWith("InstallerSha256:", StringComparison.OrdinalIgnoreCase))
            {
                var sha = CleanYamlValue(line["InstallerSha256:".Length..]);
                if (Regex.IsMatch(sha, @"^[a-fA-F0-9]{64}$"))
                    currentSha = sha.ToLowerInvariant();
            }
        }
        Flush();
        return results;
    }

    private static string CleanYamlValue(string s) => s.Trim().Trim('\'', '"');

    private static WingetEntry SelectBestArchitectureEntry(List<WingetEntry> entries, ArchitectureType target)
    {
        int Score(WingetEntry e)
        {
            int s = 0;
            var a = e.Arch.ToLowerInvariant();
            if (target == ArchitectureType.X64)
            {
                if (a == "x64") s += 100;
                else if (a == "neutral") s += 50;
                else if (a == "x86") s += 20;
            }
            else if (target == ArchitectureType.X86)
            {
                if (a == "x86") s += 100;
                else if (a == "neutral") s += 50;
            }
            else if (target == ArchitectureType.Arm64)
            {
                if (a == "arm64") s += 100;
                else if (a == "x64") s += 30;
            }
            else
            {
                if (a is "x64" or "neutral") s += 80;
                else if (a == "x86") s += 40;
            }

            if (string.IsNullOrWhiteSpace(e.Locale) || e.Locale.StartsWith("en", StringComparison.OrdinalIgnoreCase))
                s += 25;
            if (e.Url.Contains("MUI", StringComparison.OrdinalIgnoreCase))
                s += 10;

            return s;
        }

        return entries.OrderByDescending(Score).First();
    }
}

/// <summary>
/// Generic official publisher web page parser configured per-package with an explicit official
/// download page URL and regex pattern (used for CPU-Z, HWMonitor, Wireshark, Nmap, Prime95,
/// WizTree, AIDA64, PowerISO, AnyBurn, Advanced IP Scanner).
/// </summary>
public sealed class RegexOfficialPageAdapter : ISourceAdapter
{
    public string AdapterKey => "RegexOfficialPage";

    public async Task<ResolvedDownloadAsset> ResolveAsync(
        PackageManifest manifest, PackageVariant variant, string language, HttpClient httpClient, CancellationToken ct = default)
    {
        var spec = variant.DownloadUrlOverride ?? manifest.Source.AdapterParameter;
        if (string.IsNullOrWhiteSpace(spec))
            throw new InvalidOperationException($"RegexOfficialPage adapter parameter missing for {manifest.Id}.");

        // Format: pageUrl||regexPattern[||fallbackDirectUrl]
        var parts = spec.Split("||", StringSplitOptions.None);
        var pageUrl = parts[0].Trim();
        var pattern = parts.Length > 1 ? parts[1].Trim() : string.Empty;
        var fallbackUrl = parts.Length > 2 ? parts[2].Trim() : null;

        string? matchedUrl = null;
        string? detectedVersion = null;

        try
        {
            var html = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, pageUrl, ct).ConfigureAwait(false);
            var m = Regex.Match(html, pattern, RegexOptions.IgnoreCase);
            if (m.Success)
            {
                matchedUrl = m.Groups["url"].Success ? m.Groups["url"].Value : m.Groups[1].Value;
                if (m.Groups["ver"].Success && !string.IsNullOrWhiteSpace(m.Groups["ver"].Value))
                    detectedVersion = m.Groups["ver"].Value.Replace('_', '.');
                else if (m.Groups.Count > 2 && !string.IsNullOrWhiteSpace(m.Groups[2].Value))
                    detectedVersion = m.Groups[2].Value.Replace('_', '.');
            }
        }
        catch
        {
            if (string.IsNullOrWhiteSpace(fallbackUrl))
                throw;
        }

        if (string.IsNullOrWhiteSpace(matchedUrl))
        {
            if (!string.IsNullOrWhiteSpace(fallbackUrl))
                matchedUrl = fallbackUrl;
            else
                throw new InvalidOperationException($"Could not locate official download link on {pageUrl} for {manifest.Name}.");
        }

        // Resolve relative URLs cleanly against the official page URL
        if (!Uri.TryCreate(matchedUrl, UriKind.Absolute, out _))
        {
            matchedUrl = new Uri(new Uri(pageUrl), matchedUrl).ToString();
        }

        // CPUID official product pages link /downloads/<app>/<file> (HTML wrapper) while download.cpuid.com/<app>/<file> serves the official binary
        if (matchedUrl.StartsWith("https://www.cpuid.com/downloads/", StringComparison.OrdinalIgnoreCase))
        {
            matchedUrl = "https://download.cpuid.com/" + matchedUrl["https://www.cpuid.com/downloads/".Length..];
        }

        var fileName = variant.ExpectedFileName;
        if (string.IsNullOrWhiteSpace(fileName))
            fileName = AdapterHttpHelpers.ExtractSafeFileNameFromUrl(matchedUrl, $"{manifest.Id}-{variant.VariantId}.exe");

        if (string.IsNullOrWhiteSpace(detectedVersion))
        {
            var vm = Regex.Match(fileName, @"(\d+(?:[._]\d+){1,3})");
            detectedVersion = vm.Success ? vm.Groups[1].Value.Replace('_', '.') : manifest.Version;
        }

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = true,
            DownloadUrl = matchedUrl,
            FileName = fileName,
            Version = detectedVersion,
            OfficialManualPageUrl = manifest.Source.OfficialPageUrl,
            CustomUserAgent = AdapterHttpHelpers.BrowserUserAgent,
            RefererUrl = pageUrl
        };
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
        var html = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, "https://pdanet.co/install/", ct).ConfigureAwait(false);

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
            OfficialManualPageUrl = "https://pdanet.co/install/",
            CustomUserAgent = AdapterHttpHelpers.BrowserUserAgent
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
        var suffix = variant.Architecture switch
        {
            ArchitectureType.X86 => @"\.exe",
            ArchitectureType.Arm64 => @"-arm64\.exe",
            _ => @"-x64\.exe"
        };

        // Primary: 7-zip.org homepage links latest official ip7z GitHub release (e.g. 26.06)
        try
        {
            var homeHtml = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, "https://www.7-zip.org/", ct).ConfigureAwait(false);
            var gm = Regex.Match(homeHtml, $@"https://github\.com/ip7z/7zip/releases/download/([^/""']+)/(7z\d+{suffix})", RegexOptions.IgnoreCase);
            if (gm.Success)
            {
                return new ResolvedDownloadAsset
                {
                    CanAutoDownload = true,
                    DownloadUrl = gm.Value,
                    FileName = gm.Groups[2].Value,
                    Version = gm.Groups[1].Value,
                    OfficialManualPageUrl = "https://www.7-zip.org/download.html"
                };
            }
        }
        catch { }

        // Fallback: 7-zip.org/download.html hosted archive
        var html = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, "https://www.7-zip.org/download.html", ct).ConfigureAwait(false);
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
        var html = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, baseUrl, ct).ConfigureAwait(false);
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
        var html = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, "https://www.sumatrapdfreader.org/download-free-pdf-viewer", ct).ConfigureAwait(false);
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
        var dirArch = variant.Architecture == ArchitectureType.X86 ? "x86" : "x86_64";
        var fileArch = variant.Architecture == ArchitectureType.X86 ? "x86" : "x86-64";
        var file = $"LibreOffice_{latest}_Win_{fileArch}.msi";
        var url = $"https://download.documentfoundation.org/libreoffice/stable/{latest}/win/{dirArch}/{file}";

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
        var html = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(httpClient, "https://www.voidtools.com/downloads/", ct).ConfigureAwait(false);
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
        // Primary: official Microsoft Winget manifest for OfficeDeploymentTool (fast, reliable, SHA-256 verified)
        try
        {
            var winget = new WingetManifestAdapter();
            var odtManifest = new PackageManifest
            {
                Id = manifest.Id,
                Name = manifest.Name,
                Version = manifest.Version,
                Source = new SourceSpec
                {
                    Adapter = "WingetManifest",
                    OfficialPageUrl = "https://www.microsoft.com/en-us/download/details.aspx?id=49117",
                    AdapterParameter = "manifests/m/Microsoft/OfficeDeploymentTool"
                }
            };
            var resolved = await winget.ResolveAsync(odtManifest, variant, language, httpClient, ct).ConfigureAwait(false);
            if (resolved.CanAutoDownload && !string.IsNullOrWhiteSpace(resolved.DownloadUrl))
            {
                resolved.GuidanceMessage = "After downloading ODT, use the Office Deployment Builder to generate configuration.xml and pull the full local offline Office source to your external drive.";
                return resolved;
            }
        }
        catch
        {
            // Fall through to Download Center HTML scrape
        }

        // Secondary fallback: Microsoft Download Center ID 49117
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(12));
            var html = await AdapterHttpHelpers.GetStringWithBrowserUaAsync(
                httpClient, "https://www.microsoft.com/en-us/download/details.aspx?id=49117", cts.Token).ConfigureAwait(false);
            var m = Regex.Match(html, @"https://download\.microsoft\.com/download/[^\s""'<>]+officedeploymenttool[^\s""'<>]+\.exe", RegexOptions.IgnoreCase);
            if (m.Success)
            {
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
        catch { }

        return new ResolvedDownloadAsset
        {
            CanAutoDownload = false,
            OfficialManualPageUrl = "https://www.microsoft.com/en-us/download/details.aspx?id=49117",
            GuidanceMessage = "Download Microsoft Office Deployment Tool (ODT) from Microsoft Download Center (ID 49117) or use the Office Deployment tab to generate XML & download offline media."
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
