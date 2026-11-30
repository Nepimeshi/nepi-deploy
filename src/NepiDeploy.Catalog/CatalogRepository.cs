using System.Text.Json;
using NepiDeploy.Core;
using NepiDeploy.Core.Models;
using NepiDeploy.Core.Storage;

namespace NepiDeploy.Catalog;

public sealed class CatalogQuery
{
    public string? SearchText { get; set; }
    public PackageCategory? Category { get; set; }
    public ArchitectureType? Architecture { get; set; }
    public string? Language { get; set; }
    public bool OnlyOfflineReady { get; set; }
    public bool OnlyCommercialSafe { get; set; }
    public string? DiagnosticSubcategory { get; set; }
    public int Offset { get; set; }
    public int Limit { get; set; } = 100;
}

/// <summary>
/// Manages lazy-loaded JSON package manifests stored in Data/Catalog/ so packages can be added
/// or updated externally without recompiling Nepi Deploy.
/// </summary>
public sealed class CatalogRepository
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Increment whenever built-in package download adapters or manifest definitions are upgraded
    /// so existing portable installs refresh built-in JSON manifests automatically while keeping custom user manifests intact.
    /// </summary>
    public const int BuiltInCatalogRevision = 2;

    private readonly PortableStorageManager _storage;
    private readonly Dictionary<string, PackageManifest> _manifestCache = new(StringComparer.OrdinalIgnoreCase);
    private List<string> _catalogIndexIds = new();
    private bool _initialized;

    public CatalogRepository(PortableStorageManager storage)
    {
        _storage = storage;
    }

    public int TotalCount
    {
        get
        {
            EnsureInitialized();
            return _catalogIndexIds.Count;
        }
    }

    public void EnsureInitialized()
    {
        if (_initialized) return;

        Directory.CreateDirectory(_storage.CatalogDirectory);
        var builtIn = BuiltInCatalogDefinitions.BuildAll();

        var revMarkerPath = Path.Combine(_storage.CatalogDirectory, ".catalog-revision");
        int storedRev = 0;
        if (File.Exists(revMarkerPath))
        {
            int.TryParse(File.ReadAllText(revMarkerPath).Trim(), out storedRev);
        }
        bool refreshBuiltIn = storedRev < BuiltInCatalogRevision;

        // Seed missing JSON manifests (or upgrade built-in manifests when catalog revision advances)
        foreach (var manifest in builtIn)
        {
            var filePath = GetManifestFilePath(manifest.Id);
            if (!File.Exists(filePath) || refreshBuiltIn)
            {
                try
                {
                    File.WriteAllText(filePath, JsonSerializer.Serialize(manifest, JsonOpts));
                }
                catch
                {
                    // Fallback to in-memory if drive is read-only
                }
            }
            _manifestCache[manifest.Id] = manifest;
        }

        if (refreshBuiltIn)
        {
            try { File.WriteAllText(revMarkerPath, BuiltInCatalogRevision.ToString()); } catch { }
        }

        // Load any custom or updated JSON manifests from Data/Catalog/
        if (Directory.Exists(_storage.CatalogDirectory))
        {
            foreach (var file in Directory.EnumerateFiles(_storage.CatalogDirectory, "*.json"))
            {
                try
                {
                    var json = File.ReadAllText(file);
                    var parsed = JsonSerializer.Deserialize<PackageManifest>(json, JsonOpts);
                    if (parsed != null && !string.IsNullOrWhiteSpace(parsed.Id))
                    {
                        _manifestCache[parsed.Id] = parsed;
                    }
                }
                catch
                {
                    // Ignore malformed user manifests safely
                }
            }
        }

        _catalogIndexIds = _manifestCache.Values
            .OrderBy(m => m.Category)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .Select(m => m.Id)
            .ToList();

        _initialized = true;
    }

    public PackageManifest? GetById(string packageId)
    {
        EnsureInitialized();
        if (_manifestCache.TryGetValue(packageId, out var cached))
            return cached;

        var file = GetManifestFilePath(packageId);
        if (File.Exists(file))
        {
            var manifest = JsonSerializer.Deserialize<PackageManifest>(File.ReadAllText(file), JsonOpts);
            if (manifest != null)
            {
                _manifestCache[manifest.Id] = manifest;
                return manifest;
            }
        }
        return null;
    }

    public IReadOnlyList<PackageManifest> GetAll()
    {
        EnsureInitialized();
        return _catalogIndexIds
            .Select(id => _manifestCache[id])
            .ToList();
    }

    public IReadOnlyList<PackageManifest> Query(CatalogQuery filter, IReadOnlyCollection<string>? downloadedPackageIds = null)
    {
        EnsureInitialized();
        IEnumerable<PackageManifest> items = _catalogIndexIds.Select(id => _manifestCache[id]);

        if (filter.Category.HasValue)
            items = items.Where(m => m.Category == filter.Category.Value);

        if (!string.IsNullOrWhiteSpace(filter.DiagnosticSubcategory))
            items = items.Where(m => string.Equals(m.DiagnosticSubcategory, filter.DiagnosticSubcategory, StringComparison.OrdinalIgnoreCase));

        if (filter.Architecture.HasValue)
            items = items.Where(m => m.Variants.Any(v => v.Architecture == filter.Architecture.Value || v.Architecture == ArchitectureType.Any));

        if (!string.IsNullOrWhiteSpace(filter.Language) && !string.Equals(filter.Language, "All", StringComparison.OrdinalIgnoreCase))
            items = items.Where(m => m.AvailableLanguages.Any(l => l.Equals(filter.Language, StringComparison.OrdinalIgnoreCase)) || m.AvailableLanguages.Contains("Multi"));

        if (filter.OnlyOfflineReady && downloadedPackageIds != null)
            items = items.Where(m => downloadedPackageIds.Contains(m.Id));

        if (filter.OnlyCommercialSafe)
            items = items.Where(m => !m.License.RequiresCommercialWarning);

        if (!string.IsNullOrWhiteSpace(filter.SearchText))
        {
            var q = filter.SearchText.Trim();
            items = items.Where(m =>
                m.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.Publisher.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.Id.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        if (filter.Offset > 0)
            items = items.Skip(filter.Offset);

        if (filter.Limit > 0)
            items = items.Take(filter.Limit);

        return items.ToList();
    }

    public void SaveManifest(PackageManifest manifest)
    {
        Directory.CreateDirectory(_storage.CatalogDirectory);
        var path = GetManifestFilePath(manifest.Id);
        File.WriteAllText(path, JsonSerializer.Serialize(manifest, JsonOpts));
        _manifestCache[manifest.Id] = manifest;
        if (!_catalogIndexIds.Contains(manifest.Id, StringComparer.OrdinalIgnoreCase))
            _catalogIndexIds.Add(manifest.Id);
    }

    public void UpdateDiscoveredVersion(string packageId, string version, string? changelog = null)
    {
        var manifest = GetById(packageId);
        if (manifest == null) return;
        manifest.Version = version;
        if (!string.IsNullOrWhiteSpace(changelog))
            manifest.Changelog = changelog;
        SaveManifest(manifest);
    }

    private string GetManifestFilePath(string packageId) =>
        Path.Combine(_storage.CatalogDirectory, $"{PortableStorageManager.SanitizeFileName(packageId)}.json");
}
