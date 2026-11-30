using NepiDeploy.Core;
using NepiDeploy.Core.Models;

namespace NepiDeploy.Catalog;

public sealed record CategoryOverlapGroup(
    PackageCategory Category,
    string CategoryName,
    List<PackageManifest> Packages,
    bool IsHighConflictRisk,
    string GuidanceNote);

/// <summary>
/// Detects when two or more competing applications from the same overlapping category
/// (Office suites, PDF viewers, Browsers, Download Managers, Graphics Drivers, ISO tools)
/// are selected or queued together, while allowing complementary tools (Utilities, Runtimes,
/// Monitoring, Benchmarks, Phone Companion pairs) without false spam.
/// </summary>
public static class CategoryOverlapDetector
{
    public static bool IsOverlapWarningCategory(PackageCategory category) => category is
        PackageCategory.Office
        or PackageCategory.PDF
        or PackageCategory.Browsers
        or PackageCategory.DownloadManagers
        or PackageCategory.GPUDrivers
        or PackageCategory.ISO;

    public static List<PackageManifest> FindExistingInSameCategory(
        PackageManifest candidate,
        IEnumerable<string> currentlySelectedIds,
        IReadOnlyList<PackageManifest> allCatalog)
    {
        if (!IsOverlapWarningCategory(candidate.Category))
            return new List<PackageManifest>();

        var selectedSet = new HashSet<string>(currentlySelectedIds, StringComparer.OrdinalIgnoreCase);
        return allCatalog
            .Where(m => m.Category == candidate.Category
                        && !m.Id.Equals(candidate.Id, StringComparison.OrdinalIgnoreCase)
                        && selectedSet.Contains(m.Id))
            .ToList();
    }

    public static List<CategoryOverlapGroup> FindAllCategoryOverlaps(IEnumerable<PackageManifest> packages)
    {
        var groups = new List<CategoryOverlapGroup>();
        foreach (var grp in packages.GroupBy(p => p.Category))
        {
            if (!IsOverlapWarningCategory(grp.Key)) continue;
            var list = grp.ToList();
            if (list.Count < 2) continue;

            bool highRisk = grp.Key is PackageCategory.Office or PackageCategory.GPUDrivers or PackageCategory.PDF or PackageCategory.DownloadManagers;
            string note = grp.Key switch
            {
                PackageCategory.Office => "Installing multiple Office suites on one PC can cause Click-to-Run conflicts or broken file associations.",
                PackageCategory.GPUDrivers => "Installing multiple graphics driver packages simultaneously can destabilize display output.",
                PackageCategory.PDF => "Multiple PDF applications will compete for default .pdf file associations.",
                PackageCategory.DownloadManagers => "Multiple download managers may conflict over browser download capture hooks.",
                PackageCategory.Browsers => "Multiple browsers can coexist safely; confirm you want more than one installed.",
                PackageCategory.ISO => "Multiple ISO / bootable USB utilities selected; confirm you need more than one.",
                _ => "Multiple applications from the same category are selected. Confirm this is intentional."
            };

            groups.Add(new CategoryOverlapGroup(
                grp.Key,
                PackageMetadataHelpers.CategoryDisplayName(grp.Key),
                list,
                highRisk,
                note));
        }
        return groups;
    }
}
