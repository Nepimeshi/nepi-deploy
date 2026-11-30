using System.Diagnostics;
using System.Drawing.Drawing2D;
using NepiDeploy.App.Dialogs;
using NepiDeploy.App.Theme;
using NepiDeploy.Catalog;
using NepiDeploy.Core;
using NepiDeploy.Core.Models;
using NepiDeploy.Core.Security;
using NepiDeploy.Download;
using NepiDeploy.Install;
using NepiDeploy.Reporting;

namespace NepiDeploy.App.Views;

/// <summary>
/// Unified Software Library + Integrated Download Manager:
/// - Displays all 15 expandable categories with exact/estimated MB or GB sizes on every package.
/// - Displays distinctly colored horizontal progress bars directly under any package when downloading,
///   paused, verifying, installing, or failed (Blue=Download, Amber=Paused, Purple=Verifying, Mint=Installing, Red=Failed).
/// - Inline Pause, Resume, Cancel, Retry, Download, and Details controls directly on each package row.
/// </summary>
public sealed class UnifiedLibraryView : UserControl, IRefreshableView
{
    private readonly AppServices _svc;
    private readonly Action<int> _navigateTo;
    private ThemePalette _palette;

    private readonly RoundedSummaryCard _summaryCard;
    private readonly TextBox _txtSearch = new();
    private readonly FlowLayoutPanel _filterPillStrip = new();
    private readonly List<Button> _filterButtons = new();
    private readonly ModernCategoryCardsCanvas _cardsCanvas;
    private readonly RoundedInstallFooterCard _footerCard;

    private int _activeFilterIndex; // 0=All, 1=Selected, 2=Active Downloads, 3=Downloaded, 4=Pending, 5=Installed, 6=Not Installed, 7=Updates
    private bool _isDeployingSession;
    private readonly HashSet<string> _sessionCompletedInstallBars = new(StringComparer.OrdinalIgnoreCase);

    private static readonly string[] FilterLabels =
    {
        "All", "Selected", "Active Downloads", "Downloaded", "Pending", "Installed", "Not Installed", "Updates"
    };

    public UnifiedLibraryView(AppServices svc, ThemePalette palette, Action<int> navigateTo)
    {
        _svc = svc;
        _palette = palette;
        _navigateTo = navigateTo;
        Dock = DockStyle.Fill;
        Padding = new Padding(NativeUiHelpers.S(this, 26), NativeUiHelpers.S(this, 8), NativeUiHelpers.S(this, 26), NativeUiHelpers.S(this, 16));

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, NativeUiHelpers.S(this, 148))); // 0: Hero summary card + progress bar
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));                               // 1: Section title + search + filter pills
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));                           // 2: Rounded category cards canvas (with inline bars)
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, NativeUiHelpers.S(this, 118))); // 3: Bottom rounded Install / Download footer card

        // 0. Hero Summary Card
        _summaryCard = new RoundedSummaryCard(palette) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };
        _summaryCard.OfficeOdtClicked += (_, _) => { using var d = new OfficeDeploymentDialog(_svc, _palette); d.ShowDialog(this); RefreshView(); };
        _summaryCard.RescanClicked += async (_, _) => { await _svc.RefreshInstalledStatusScanAsync(); RefreshView(); };
        _summaryCard.ElevateClicked += (_, _) => RestartAsAdmin();
        root.Controls.Add(_summaryCard, 0, 0);

        // 1. Section Bar + Search + Filter Pills
        var sectionBar = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = 2, Margin = new Padding(0, 2, 0, 8) };
        sectionBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        sectionBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var lblSection = NativeUiHelpers.CreateLabel("Software categories & downloads", 11.5f, FontStyle.Bold);
        lblSection.Padding = new Padding(2, 4, 0, 4);

        var rightMini = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        var btnExpAll = CreateSubtleMiniBtn("Expand All", palette);
        btnExpAll.Click += (_, _) => { _svc.LibraryState.CollapsedCategories.Clear(); _svc.SaveLibraryState(); RefreshView(); };
        var btnColAll = CreateSubtleMiniBtn("Collapse All", palette);
        btnColAll.Click += (_, _) =>
        {
            foreach (PackageCategory c in Enum.GetValues<PackageCategory>()) _svc.LibraryState.CollapsedCategories.Add(c.ToString());
            _svc.SaveLibraryState();
            RefreshView();
        };
        var btnClearSel = CreateSubtleMiniBtn("Clear Selected", palette);
        btnClearSel.Click += (_, _) => { _svc.LibraryState.SelectedPackageIds.Clear(); _svc.SaveLibraryState(); RefreshView(); };
        rightMini.Controls.AddRange(new Control[] { btnExpAll, btnColAll, btnClearSel });

        sectionBar.Controls.Add(lblSection, 0, 0);
        sectionBar.Controls.Add(rightMini, 1, 0);

        var searchAndPills = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 4, 0, 2) };
        _txtSearch.Width = NativeUiHelpers.S(this, 230);
        _txtSearch.BorderStyle = BorderStyle.FixedSingle;
        _txtSearch.Font = new Font("Segoe UI", 9.2f);
        _txtSearch.PlaceholderText = "Search apps or categories...";
        _txtSearch.Margin = new Padding(0, 2, NativeUiHelpers.S(this, 10), 2);
        _txtSearch.TextChanged += (_, _) => RebuildCanvasData();
        searchAndPills.Controls.Add(_txtSearch);

        _filterPillStrip.AutoSize = true;
        _filterPillStrip.WrapContents = true;
        _filterPillStrip.Margin = new Padding(0);
        for (int i = 0; i < FilterLabels.Length; i++)
        {
            int idx = i;
            var btn = new Button
            {
                Text = FilterLabels[i],
                UseMnemonic = false,
                FlatStyle = FlatStyle.Flat,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Height = NativeUiHelpers.S(this, 28),
                Padding = new Padding(NativeUiHelpers.S(this, 10), 0, NativeUiHelpers.S(this, 10), 0),
                Margin = new Padding(0, 1, NativeUiHelpers.S(this, 6), 2),
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 8.4f, FontStyle.Bold)
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.Click += (_, _) => { _activeFilterIndex = idx; UpdateFilterPillStyles(); RebuildCanvasData(); };
            _filterButtons.Add(btn);
            _filterPillStrip.Controls.Add(btn);
        }
        searchAndPills.Controls.Add(_filterPillStrip);
        sectionBar.Controls.Add(searchAndPills, 0, 1);
        sectionBar.SetColumnSpan(searchAndPills, 2);
        root.Controls.Add(sectionBar, 0, 1);

        // 2. Scrollable Rounded Category Cards Canvas with per-package progress bars & download controls
        _cardsCanvas = new ModernCategoryCardsCanvas(palette) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };
        _cardsCanvas.TogglePackageSelection += (_, pkgId) =>
        {
            if (!_svc.LibraryState.SelectedPackageIds.Add(pkgId))
                _svc.LibraryState.SelectedPackageIds.Remove(pkgId);
            _svc.SaveLibraryState();
            RebuildCanvasData();
        };
        _cardsCanvas.ToggleCategoryCollapse += (_, cat) =>
        {
            var key = cat.ToString();
            if (!_svc.LibraryState.CollapsedCategories.Add(key))
                _svc.LibraryState.CollapsedCategories.Remove(key);
            _svc.SaveLibraryState();
            RebuildCanvasData();
        };
        _cardsCanvas.SelectDownloadedInCategory += (_, cat) => SelectAllDownloadedInCategory(cat);
        _cardsCanvas.DownloadMissingInCategory += (_, cat) => DownloadMissingInCategory(cat);
        _cardsCanvas.DownloadSelectedInCategory += (_, cat) => DownloadSelectedInCategory(cat);
        _cardsCanvas.DeselectCategory += (_, cat) => DeselectAllInCategory(cat);
        _cardsCanvas.QuickDownloadPackage += (_, pkg) => QuickDownloadSingle(pkg);
        _cardsCanvas.PauseDownloadTask += (_, taskId) => _svc.Downloads.PauseDownload(taskId);
        _cardsCanvas.ResumeDownloadTask += (_, taskId) => { try { _svc.Downloads.ResumeDownload(taskId); } catch (Exception ex) { MessageBox.Show(this, ex.Message); } };
        _cardsCanvas.CancelDownloadTask += (_, taskId) => _svc.Downloads.CancelDownload(taskId);
        _cardsCanvas.OpenPackageDetails += (_, pkg) =>
        {
            using var dlg = new PackageDetailsDialog(_svc, pkg, _palette);
            dlg.ShowDialog(this);
            RefreshView();
        };
        root.Controls.Add(_cardsCanvas, 0, 2);

        // 3. Bottom Sticky Footer Card
        _footerCard = new RoundedInstallFooterCard(palette) { Dock = DockStyle.Fill };
        _footerCard.InstallClicked += async (_, _) => await RunInstallOnDeviceWorkflowAsync();
        _footerCard.DownloadSelectedClicked += (_, _) => DownloadAllSelectedMissing();
        root.Controls.Add(_footerCard, 0, 3);

        Controls.Add(root);

        _svc.LibraryStateChanged += (_, _) =>
        {
            if (IsHandleCreated && !IsDisposed) BeginInvoke(RebuildCanvasData);
        };
        _svc.InstallQueue.ItemChanged += (_, item) =>
        {
            if (item.Status is InstallStatus.InstalledAndVerified or InstallStatus.AlreadyInstalled or InstallStatus.RebootRequired or InstallStatus.ActivationRequired)
                _sessionCompletedInstallBars.Add(item.PackageId);
            if (IsHandleCreated && !IsDisposed) BeginInvoke(RebuildCanvasData);
        };

        ApplyTheme(palette);
    }

    private static Button CreateSubtleMiniBtn(string text, ThemePalette p)
    {
        var b = NativeUiHelpers.CreateStyledButton(text, p, height: 26);
        b.Font = new Font("Segoe UI", 8.2f);
        b.Padding = new Padding(8, 0, 8, 0);
        b.MinimumSize = new Size(64, 26);
        b.Margin = new Padding(6, 2, 0, 0);
        return b;
    }

    public void RefreshView() => RebuildCanvasData();

    private void RebuildCanvasData()
    {
        var all = _svc.Catalog.GetAll();
        var downloadedLib = _svc.Storage.LoadDownloadedLibrary()
            .GroupBy(r => r.PackageId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.DownloadedAtUtc).ToList(), StringComparer.OrdinalIgnoreCase);

        var activeDownloadsByPkg = _svc.Downloads.GetQueueSnapshot()
            .GroupBy(d => d.PackageId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);

        var activeInstallsByPkg = _svc.InstallQueue.GetQueueSnapshot()
            .GroupBy(q => q.PackageId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);

        int totalAvail = all.Count;
        int totalDownloaded = 0;
        int totalPending = 0;
        int activeDlCount = 0;
        int selectedReady = 0;
        int selectedNeedDownload = 0;
        long selectedTotalBytes = 0;

        string search = _txtSearch.Text.Trim();
        var groups = new List<CategoryCardModel>();

        foreach (PackageCategory cat in Enum.GetValues<PackageCategory>())
        {
            var catApps = all.Where(m => m.Category == cat).ToList();
            var rows = new List<AppRowModel>();
            int catSelected = 0, catDownloaded = 0, catPending = 0, catInstalled = 0;

            foreach (var m in catApps)
            {
                downloadedLib.TryGetValue(m.Id, out var copies);
                activeDownloadsByPkg.TryGetValue(m.Id, out var dlTask);
                activeInstallsByPkg.TryGetValue(m.Id, out var instTask);

                var dlBadge = _svc.GetDownloadBadge(m.Id, copies, out var pct);
                var instBadge = _svc.GetInstallBadge(m.Id);
                bool isSel = _svc.LibraryState.SelectedPackageIds.Contains(m.Id);
                bool isDl = dlBadge is UnifiedDownloadBadge.Downloaded or UnifiedDownloadBadge.UpdateAvailable;
                bool isInst = instBadge is UnifiedInstallBadge.Installed or UnifiedInstallBadge.AlreadyInstalled or UnifiedInstallBadge.RebootRequired or UnifiedInstallBadge.ActivationRequired;
                bool isActiveTransfer = dlTask != null && dlTask.Status is DownloadStatus.Queued or DownloadStatus.Resolving or DownloadStatus.Downloading or DownloadStatus.Verifying or DownloadStatus.Paused or DownloadStatus.Failed;

                if (isDl) { totalDownloaded++; catDownloaded++; } else { totalPending++; catPending++; }
                if (isInst) catInstalled++;
                if (isActiveTransfer) activeDlCount++;

                // Compute exact or estimated package size in MB / GB
                long exactBytes = copies?.Count > 0
                    ? copies[0].FileSizeBytes
                    : (dlTask != null && dlTask.TotalBytes > 0 ? dlTask.TotalBytes : 0);
                long displayBytes = exactBytes > 0 ? exactBytes : PackageSizeEstimates.GetEstimatedBytes(m);
                bool isEstimated = exactBytes <= 0;
                string sizeLabel = isEstimated
                    ? $"~{PackageMetadataHelpers.FormatBytes(displayBytes)}"
                    : PackageMetadataHelpers.FormatBytes(displayBytes);

                if (isSel)
                {
                    catSelected++;
                    selectedTotalBytes += displayBytes;
                    if (isDl) selectedReady++; else selectedNeedDownload++;
                }

                if (!MatchesFilter(m, search, isSel, dlBadge, instBadge, isActiveTransfer)) continue;

                // Determine inline progress bar state & color directly under this package row!
                var bar = BuildRowProgressBar(m.Id, dlTask, instTask, dlBadge, instBadge);

                rows.Add(new AppRowModel
                {
                    Manifest = m,
                    IsSelected = isSel,
                    DownloadBadge = dlBadge,
                    DownloadPercent = pct,
                    InstallBadge = instBadge,
                    VersionText = copies?.Count > 0 ? copies[0].Version : m.Version,
                    SizeText = sizeLabel,
                    IsEstimatedSize = isEstimated,
                    IsManualVendor = m.Source.Adapter is "OfficialWebManual" or "NvidiaDriver" or "AmdDriver" or "IntelDriver" || m.Source.ImportOnly,
                    ActiveDownloadTask = dlTask,
                    ProgressBar = bar
                });
            }

            if (rows.Count == 0) continue;

            bool forceExpand = !string.IsNullOrEmpty(search) || _activeFilterIndex != 0;
            bool collapsed = !forceExpand && _svc.LibraryState.CollapsedCategories.Contains(cat.ToString());

            var selectedInCat = catApps.Where(m => _svc.LibraryState.SelectedPackageIds.Contains(m.Id)).ToList();
            var catOverlap = CategoryOverlapDetector.FindAllCategoryOverlaps(selectedInCat).FirstOrDefault();

            groups.Add(new CategoryCardModel
            {
                Category = cat,
                Title = PackageMetadataHelpers.CategoryDisplayName(cat),
                SelectedCount = catSelected,
                DownloadedCount = catDownloaded,
                PendingCount = catPending,
                InstalledCount = catInstalled,
                IsCollapsed = collapsed,
                OverlapWarningText = catOverlap != null ? $"Warning: {catSelected} apps selected in {catOverlap.CategoryName} — {catOverlap.GuidanceNote}" : null,
                Rows = rows
            });
        }

        // Update "Active Downloads" filter pill text dynamically if transfers are active
        _filterButtons[2].Text = activeDlCount > 0 ? $"Active Downloads ({activeDlCount})" : "Active Downloads";

        _summaryCard.UpdateMetrics(totalAvail, totalDownloaded, totalPending, activeDlCount, FileVerificationService.IsRunningAsAdministrator());
        _cardsCanvas.SetGroups(groups);
        _footerCard.UpdateState(_svc.LibraryState.SelectedPackageIds.Count, selectedReady, selectedNeedDownload, selectedTotalBytes, _isDeployingSession);
    }

    private RowProgressBarState? BuildRowProgressBar(
        string packageId,
        DownloadQueueItem? dlTask,
        InstallQueueItem? instTask,
        UnifiedDownloadBadge dlBadge,
        UnifiedInstallBadge instBadge)
    {
        // Priority 1: Active Installation bar (Mint Emerald for Installing / Verifying, Red for Failed)
        if (instTask != null)
        {
            if (instTask.Status == InstallStatus.Running)
                return new RowProgressBarState(ProgressBarKind.Installing, 62, $"Installing {instTask.PackageName} sequentially...");
            if (instTask.Status == InstallStatus.Verifying)
                return new RowProgressBarState(ProgressBarKind.Installing, 90, "Verifying installation independently...");
            if (instTask.Status == InstallStatus.Failed)
                return new RowProgressBarState(ProgressBarKind.Failed, 100, $"Install failed: {instTask.ErrorDetails ?? instTask.ResultMessage}");
            if (_sessionCompletedInstallBars.Contains(packageId) &&
                instTask.Status is InstallStatus.InstalledAndVerified or InstallStatus.AlreadyInstalled or InstallStatus.RebootRequired or InstallStatus.ActivationRequired)
            {
                return new RowProgressBarState(ProgressBarKind.InstallComplete, 100, instTask.ResultMessage);
            }
        }

        // Priority 2: Active / Paused / Verifying / Failed Download bar (Blue=Download, Amber=Paused, Purple=Verifying, Red=Failed)
        if (dlTask != null)
        {
            switch (dlTask.Status)
            {
                case DownloadStatus.Queued:
                    return new RowProgressBarState(ProgressBarKind.Downloading, 5, "Queued for download...");
                case DownloadStatus.Resolving:
                    return new RowProgressBarState(ProgressBarKind.Downloading, 10, dlTask.StatusMessage);
                case DownloadStatus.Downloading:
                    var speed = dlTask.BytesPerSecond > 0 ? $"  •  {PackageMetadataHelpers.FormatBytes((long)dlTask.BytesPerSecond)}/s" : "";
                    var eta = dlTask.EstimatedRemaining.HasValue ? $"  •  ETA {dlTask.EstimatedRemaining.Value:mm\\:ss}" : "";
                    var bytesStr = dlTask.TotalBytes > 0
                        ? $"{PackageMetadataHelpers.FormatBytes(dlTask.BytesDownloaded)} / {PackageMetadataHelpers.FormatBytes(dlTask.TotalBytes)} ({dlTask.ProgressPercent:0.0}%)"
                        : $"{PackageMetadataHelpers.FormatBytes(dlTask.BytesDownloaded)} downloaded";
                    return new RowProgressBarState(ProgressBarKind.Downloading, Math.Max(4, dlTask.ProgressPercent), $"Downloading {bytesStr}{speed}{eta}");
                case DownloadStatus.Verifying:
                    return new RowProgressBarState(ProgressBarKind.Verifying, 96, "Verifying SHA-256 checksum & Authenticode digital signature...");
                case DownloadStatus.Paused:
                    return new RowProgressBarState(ProgressBarKind.Paused, Math.Max(4, dlTask.ProgressPercent),
                        $"Paused at {PackageMetadataHelpers.FormatBytes(dlTask.BytesDownloaded)} ({dlTask.ProgressPercent:0.0}%) — partial file saved for resume");
                case DownloadStatus.Failed:
                    return new RowProgressBarState(ProgressBarKind.Failed, 100, $"Download failed: {dlTask.ErrorMessage ?? dlTask.StatusMessage}");
            }
        }

        // Persisted Verification Failed indicator across restarts
        if (dlBadge == UnifiedDownloadBadge.VerificationFailed)
            return new RowProgressBarState(ProgressBarKind.Failed, 100, "Package integrity / signature verification failed — re-download or import verified copy.");

        return null;
    }

    private bool MatchesFilter(PackageManifest m, string search, bool isSelected, UnifiedDownloadBadge dl, UnifiedInstallBadge inst, bool isActiveTransfer)
    {
        if (!string.IsNullOrEmpty(search))
        {
            bool textMatch = m.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || m.Publisher.Contains(search, StringComparison.OrdinalIgnoreCase)
                || PackageMetadataHelpers.CategoryDisplayName(m.Category).Contains(search, StringComparison.OrdinalIgnoreCase);
            if (!textMatch) return false;
        }

        return _activeFilterIndex switch
        {
            1 => isSelected,
            2 => isActiveTransfer,
            3 => dl is UnifiedDownloadBadge.Downloaded or UnifiedDownloadBadge.UpdateAvailable,
            4 => dl is UnifiedDownloadBadge.NotDownloaded or UnifiedDownloadBadge.Paused or UnifiedDownloadBadge.Downloading or UnifiedDownloadBadge.VerificationFailed,
            5 => inst is UnifiedInstallBadge.Installed or UnifiedInstallBadge.AlreadyInstalled or UnifiedInstallBadge.RebootRequired or UnifiedInstallBadge.ActivationRequired,
            6 => inst is UnifiedInstallBadge.NotInstalled or UnifiedInstallBadge.Failed,
            7 => dl == UnifiedDownloadBadge.UpdateAvailable,
            _ => true
        };
    }

    private void SelectAllDownloadedInCategory(PackageCategory cat)
    {
        var lib = _svc.Storage.LoadDownloadedLibrary().GroupBy(r => r.PackageId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        foreach (var m in _svc.Catalog.GetAll().Where(x => x.Category == cat))
        {
            lib.TryGetValue(m.Id, out var c);
            var dl = _svc.GetDownloadBadge(m.Id, c, out _);
            if (dl is UnifiedDownloadBadge.Downloaded or UnifiedDownloadBadge.UpdateAvailable)
                _svc.LibraryState.SelectedPackageIds.Add(m.Id);
        }

        _svc.SaveLibraryState();
        RebuildCanvasData();
    }

    private void DeselectAllInCategory(PackageCategory cat)
    {
        foreach (var m in _svc.Catalog.GetAll().Where(x => x.Category == cat))
            _svc.LibraryState.SelectedPackageIds.Remove(m.Id);
        _svc.SaveLibraryState();
        RebuildCanvasData();
    }

    private void DownloadMissingInCategory(PackageCategory cat)
    {
        var lib = _svc.Storage.LoadDownloadedLibrary().Select(r => r.PackageId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = _svc.Catalog.GetAll().Where(m => m.Category == cat && !lib.Contains(m.Id)).ToList();
        EnqueueBatchDownloads(missing);
    }

    private void DownloadSelectedInCategory(PackageCategory cat)
    {
        var selected = _svc.Catalog.GetAll().Where(m => m.Category == cat && _svc.LibraryState.SelectedPackageIds.Contains(m.Id)).ToList();
        EnqueueBatchDownloads(selected);
    }

    private void DownloadAllSelectedMissing()
    {
        var lib = _svc.Storage.LoadDownloadedLibrary().Select(r => r.PackageId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missingSelected = _svc.Catalog.GetAll()
            .Where(m => _svc.LibraryState.SelectedPackageIds.Contains(m.Id) && !lib.Contains(m.Id))
            .ToList();
        if (missingSelected.Count == 0) return;
        EnqueueBatchDownloads(missingSelected);
    }

    private void QuickDownloadSingle(PackageManifest m)
    {
        bool manual = m.Source.Adapter is "OfficialWebManual" or "NvidiaDriver" or "AmdDriver" or "IntelDriver" || m.Source.ImportOnly;
        if (manual)
        {
            using var dlg = new PackageDetailsDialog(_svc, m, _palette);
            dlg.ShowDialog(this);
            RefreshView();
            return;
        }
        try
        {
            _svc.Downloads.EnqueueDownload(m, m.GetDefaultVariant(_svc.Settings.DefaultArchitecture), _svc.Settings.DefaultLanguage);
            RebuildCanvasData();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Download Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void EnqueueBatchDownloads(List<PackageManifest> packages)
    {
        int queued = 0;
        var manualOnly = new List<string>();
        foreach (var m in packages)
        {
            bool manual = m.Source.Adapter is "OfficialWebManual" or "NvidiaDriver" or "AmdDriver" or "IntelDriver" || m.Source.ImportOnly;
            if (manual) { manualOnly.Add(m.Name); continue; }
            try
            {
                _svc.Downloads.EnqueueDownload(m, m.GetDefaultVariant(_svc.Settings.DefaultArchitecture), _svc.Settings.DefaultLanguage);
                queued++;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Download Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning); break; }
        }
        if (manualOnly.Count > 0)
        {
            MessageBox.Show(this,
                $"Started {queued} download(s).\n\nVendor-portal packages requiring official site download + Import Local ({manualOnly.Count}):\n• " + string.Join("\n• ", manualOnly.Take(8)),
                "Download Queue", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        RebuildCanvasData();
    }

    private async Task RunInstallOnDeviceWorkflowAsync()
    {
        if (_svc.LibraryState.SelectedPackageIds.Count == 0)
        {
            MessageBox.Show(this, "Click the circle next to any downloaded application to select it, then click Install on Device.", "Install on Device", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var lib = _svc.Storage.LoadDownloadedLibrary()
            .GroupBy(r => r.PackageId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.DownloadedAtUtc).ToList(), StringComparer.OrdinalIgnoreCase);

        var selectedManifests = _svc.Catalog.GetAll().Where(m => _svc.LibraryState.SelectedPackageIds.Contains(m.Id)).ToList();
        var missing = new List<PackageManifest>();
        var ready = new List<(PackageManifest Manifest, DownloadedPackageRecord Record)>();
        var excluded = new List<(PackageManifest Manifest, string Reason)>();

        foreach (var m in selectedManifests)
        {
            lib.TryGetValue(m.Id, out var copies);
            var dl = _svc.GetDownloadBadge(m.Id, copies, out _);
            if (dl is not (UnifiedDownloadBadge.Downloaded or UnifiedDownloadBadge.UpdateAvailable) || copies == null || copies.Count == 0)
            {
                missing.Add(m);
                continue;
            }
            if (m.IsStressTest || m.PackageType == PackageType.DiagnosticBenchmark) { excluded.Add((m, "Benchmark — launch manually from Diagnostics")); continue; }
            if (m.Id.Equals("ddu", StringComparison.OrdinalIgnoreCase)) { excluded.Add((m, "DDU — launch manually in Safe Mode")); continue; }
            if (m.PackageType == PackageType.BootableIso) { excluded.Add((m, "Bootable ISO — use Mount ISO or Rufus/Ventoy")); continue; }
            if (m.PackageType == PackageType.AndroidApk) { excluded.Add((m, "Android APK — transfer manually to phone")); continue; }
            if (m.PackageType is PackageType.PortableZip or PackageType.PortableExe) { excluded.Add((m, "Portable tool — open Details to launch directly")); continue; }
            ready.Add((m, copies[0]));
        }

        if (missing.Count > 0)
        {
            using var missingDlg = new MissingPackagesDialog(missing, ready.Count > 0, _palette);
            missingDlg.ShowDialog(this);
            if (missingDlg.Decision == MissingPackagesDecision.Cancel) return;
            if (missingDlg.Decision == MissingPackagesDecision.DownloadMissing) { EnqueueBatchDownloads(missing); return; }
            if (missingDlg.Decision == MissingPackagesDecision.DeselectAndContinue)
            {
                foreach (var m in missing) _svc.LibraryState.SelectedPackageIds.Remove(m.Id);
                _svc.SaveLibraryState();
                RebuildCanvasData();
            }
        }

        if (ready.Count == 0)
        {
            var reasonList = excluded.Count > 0 ? "\n\nExcluded:\n• " + string.Join("\n• ", excluded.Select(e => $"{e.Manifest.Name}: {e.Reason}")) : "";
            MessageBox.Show(this, $"No compatible offline installers are ready to install.{reasonList}", "Install on Device", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var summaryDlg = new PreInstallSummaryDialog(ready, excluded, _palette);
        summaryDlg.ShowDialog(this);
        if (!summaryDlg.Confirmed) return;

        _isDeployingSession = true;
        RebuildCanvasData();
        var sessionResults = new List<InstallHistoryEntry>();
        void OnRecorded(object? s, InstallQueueItem item) => sessionResults.Add(new InstallHistoryEntry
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

        _svc.InstallQueue.ItemRecordedForHistory += OnRecorded;
        try
        {
            foreach (var (m, r) in ready) _svc.InstallQueue.Enqueue(m, r, silent: summaryDlg.SilentMode);
            await _svc.InstallQueue.StartAsync(safetyConfirmedForDriversAndLegacy: true);
            await _svc.RefreshInstalledStatusScanAsync();
        }
        finally
        {
            _svc.InstallQueue.ItemRecordedForHistory -= OnRecorded;
            _isDeployingSession = false;
            RefreshView();
        }

        using var finalReport = new FinalInstallReportDialog(sessionResults, _svc.Reporting, _palette);
        finalReport.ShowDialog(this);
    }

    private void UpdateFilterPillStyles()
    {
        for (int i = 0; i < _filterButtons.Count; i++)
        {
            bool active = i == _activeFilterIndex;
            var b = _filterButtons[i];
            b.BackColor = active ? _palette.MintSoftBg : _palette.SurfaceBg;
            b.ForeColor = active ? _palette.Mint : _palette.TextSecondary;
            b.FlatAppearance.BorderColor = active ? _palette.Mint : _palette.Border;
            b.FlatAppearance.MouseOverBackColor = _palette.SurfaceAltBg;
        }
    }

    private static void RestartAsAdmin()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe)) return;
            Process.Start(new ProcessStartInfo { FileName = exe, UseShellExecute = true, Verb = "runas" });
            Application.Exit();
        }
        catch (Exception ex) { MessageBox.Show($"Elevation cancelled or failed: {ex.Message}", "Administrator Elevation", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        _summaryCard.ApplyTheme(palette);
        _cardsCanvas.ApplyTheme(palette);
        _footerCard.ApplyTheme(palette);
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
        UpdateFilterPillStyles();
        RebuildCanvasData();
    }
}

internal enum ProgressBarKind
{
    Downloading,    // Blue (#6BB6FF)
    Paused,         // Amber (#E5A85C)
    Verifying,      // Purple (#A78BFA)
    Installing,     // Mint Emerald (#5FD69E)
    InstallComplete,// Mint Emerald (#5FD69E)
    Failed          // Coral Red (#F47067)
}

internal sealed record RowProgressBarState(ProgressBarKind Kind, double Percent, string Caption);

internal sealed class CategoryCardModel
{
    public PackageCategory Category { get; init; }
    public string Title { get; init; } = string.Empty;
    public int SelectedCount { get; init; }
    public int DownloadedCount { get; init; }
    public int PendingCount { get; init; }
    public int InstalledCount { get; init; }
    public bool IsCollapsed { get; init; }
    public string? OverlapWarningText { get; init; }
    public List<AppRowModel> Rows { get; init; } = new();
}

internal sealed class AppRowModel
{
    public PackageManifest Manifest { get; init; } = null!;
    public bool IsSelected { get; init; }
    public UnifiedDownloadBadge DownloadBadge { get; init; }
    public double? DownloadPercent { get; init; }
    public UnifiedInstallBadge InstallBadge { get; init; }
    public string VersionText { get; init; } = string.Empty;
    public string SizeText { get; init; } = string.Empty;
    public bool IsEstimatedSize { get; init; }
    public bool IsManualVendor { get; init; }
    public DownloadQueueItem? ActiveDownloadTask { get; init; }
    public RowProgressBarState? ProgressBar { get; init; }
}

internal sealed class RoundedSummaryCard : Control
{
    private ThemePalette _p;
    private int _available;
    private int _downloaded;
    private int _pending;
    private int _activeDownloads;
    private bool _isAdmin = true;

    private Rectangle _rcOdt;
    private Rectangle _rcRescan;
    private Rectangle _rcAdmin;

    public event EventHandler? OfficeOdtClicked;
    public event EventHandler? RescanClicked;
    public event EventHandler? ElevateClicked;

    public RoundedSummaryCard(ThemePalette p)
    {
        _p = p;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public void ApplyTheme(ThemePalette p) { _p = p; Invalidate(); }

    public void UpdateMetrics(int available, int downloaded, int pending, int activeDownloads, bool isAdmin)
    {
        _available = available;
        _downloaded = downloaded;
        _pending = pending;
        _activeDownloads = activeDownloads;
        _isAdmin = isAdmin;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(_p.WindowBg);

        int s(int px) => NativeUiHelpers.S(this, px);

        var card = new Rectangle(0, 0, Width - 1, Height - 1);
        NativeUiHelpers.FillRoundedRect(g, card, s(14), _p.SurfaceBg, _p.Border);

        using var fTitle = new Font("Segoe UI", 10.8f, FontStyle.Bold);
        using var fNum = new Font("Segoe UI", 17f, FontStyle.Bold);
        using var fLbl = new Font("Segoe UI", 8.6f);
        using var fMini = new Font("Segoe UI", 8.2f, FontStyle.Bold);

        string titleText = _activeDownloads > 0 ? $"Software library  •  {_activeDownloads} active transfer(s)" : "Software library";
        TextRenderer.DrawText(g, titleText, fTitle, new Point(s(20), s(14)), _p.TextPrimary, TextFormatFlags.NoPrefix);

        // Dynamically measured utility pills so text NEVER clips at any DPI
        int pillH = s(26);
        int pillY = s(12);
        int rx = Width - s(18);

        int wRescan = TextRenderer.MeasureText("Rescan PC", fMini).Width + s(20);
        _rcRescan = new Rectangle(rx - wRescan, pillY, wRescan, pillH);
        NativeUiHelpers.DrawPill(g, _rcRescan, "Rescan PC", fMini, _p.SurfaceAltBg, _p.TextSecondary);
        rx -= wRescan + s(8);

        int wOdt = TextRenderer.MeasureText("Office ODT", fMini).Width + s(20);
        _rcOdt = new Rectangle(rx - wOdt, pillY, wOdt, pillH);
        NativeUiHelpers.DrawPill(g, _rcOdt, "Office ODT", fMini, _p.SurfaceAltBg, _p.TextSecondary);
        rx -= wOdt + s(8);

        if (!_isAdmin)
        {
            int wAdmin = TextRenderer.MeasureText("Run as Admin", fMini).Width + s(22);
            _rcAdmin = new Rectangle(rx - wAdmin, pillY, wAdmin, pillH);
            NativeUiHelpers.DrawPill(g, _rcAdmin, "Run as Admin", fMini, _p.WarningSoftBg, _p.Warning);
        }
        else _rcAdmin = Rectangle.Empty;

        int colW = Math.Max(s(140), (Width - s(40)) / 3);
        int statY = s(46);
        int numH = TextRenderer.MeasureText("88", fNum).Height;
        DrawStat(g, s(20), statY, numH, _available.ToString(), "Available", _p.TextPrimary, fNum, fLbl);
        DrawStat(g, s(20) + colW, statY, numH, _downloaded.ToString(), "Downloaded", _p.Mint, fNum, fLbl);
        DrawStat(g, s(20) + colW * 2, statY, numH, _pending.ToString(), "Pending", _p.Warning, fNum, fLbl);

        int barH = s(7);
        var barBg = new Rectangle(s(20), Height - s(18), Math.Max(40, Width - s(40)), barH);
        NativeUiHelpers.FillRoundedRect(g, barBg, Math.Max(2, barH / 2), _p.SurfaceAltBg);
        double pct = _available > 0 ? Math.Clamp((double)_downloaded / _available, 0, 1) : 0;
        int fillW = (int)Math.Round(barBg.Width * pct);
        if (fillW > barH)
            NativeUiHelpers.FillRoundedRect(g, new Rectangle(barBg.X, barBg.Y, fillW, barBg.Height), Math.Max(2, barH / 2), _p.Mint);
    }

    private void DrawStat(Graphics g, int x, int y, int numH, string val, string cap, Color valColor, Font fNum, Font fLbl)
    {
        TextRenderer.DrawText(g, val, fNum, new Point(x, y), valColor, TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, cap, fLbl, new Point(x, y + numH + NativeUiHelpers.S(this, 2)), _p.TextSecondary, TextFormatFlags.NoPrefix);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Cursor = (_rcOdt.Contains(e.Location) || _rcRescan.Contains(e.Location) || _rcAdmin.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (_rcOdt.Contains(e.Location)) OfficeOdtClicked?.Invoke(this, EventArgs.Empty);
        else if (_rcRescan.Contains(e.Location)) RescanClicked?.Invoke(this, EventArgs.Empty);
        else if (_rcAdmin.Contains(e.Location)) ElevateClicked?.Invoke(this, EventArgs.Empty);
    }
}

internal sealed class RoundedInstallFooterCard : Control
{
    private ThemePalette _p;
    private int _selected;
    private int _ready;
    private int _needDownload;
    private long _selectedBytes;
    private bool _installing;
    private Rectangle _btnInstallRect;
    private Rectangle _btnDownloadSelRect;
    private bool _hoverInstall;
    private bool _hoverDownload;

    public event EventHandler? InstallClicked;
    public event EventHandler? DownloadSelectedClicked;

    public RoundedInstallFooterCard(ThemePalette p)
    {
        _p = p;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public void ApplyTheme(ThemePalette p) { _p = p; Invalidate(); }

    public void UpdateState(int selected, int ready, int needDownload, long selectedBytes, bool installing)
    {
        _selected = selected;
        _ready = ready;
        _needDownload = needDownload;
        _selectedBytes = selectedBytes;
        _installing = installing;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(_p.WindowBg);

        int s(int px) => NativeUiHelpers.S(this, px);

        var card = new Rectangle(0, 0, Width - 1, Height - 1);
        NativeUiHelpers.FillRoundedRect(g, card, s(14), _p.SurfaceBg, _p.Border);

        using var fHead = new Font("Segoe UI", 10.2f, FontStyle.Bold);
        using var fSub = new Font("Segoe UI", 8.8f);
        using var fBtn = new Font("Segoe UI", 10.5f, FontStyle.Bold);

        string sizeSuffix = _selected > 0 ? $"  •  {PackageMetadataHelpers.FormatBytes(_selectedBytes)}" : "";
        string leftText = (_selected == 1 ? "1 application selected" : $"{_selected} applications selected") + sizeSuffix;
        TextRenderer.DrawText(g, leftText, fHead, new Point(s(18), s(12)), _p.TextPrimary, TextFormatFlags.NoPrefix);

        string rightText = _installing ? "Installing sequentially..."
            : _selected == 0 ? "Select apps to download or install"
            : _needDownload > 0 ? $"{_needDownload} need downloading first"
            : "Ready to install";
        Color rightColor = _needDownload > 0 ? _p.Warning : (_selected > 0 ? _p.Mint : _p.TextSecondary);
        var sz = TextRenderer.MeasureText(rightText, fSub);
        TextRenderer.DrawText(g, rightText, fSub, new Point(Width - sz.Width - s(18), s(14)), rightColor, TextFormatFlags.NoPrefix);

        int btnY = s(46);
        int btnH = Math.Max(s(44), Height - btnY - s(16));
        int padX = s(16);

        if (_needDownload > 0 && !_installing)
        {
            int dlW = Math.Min(s(280), (Width - padX * 2 - s(10)) / 2);
            _btnDownloadSelRect = new Rectangle(padX, btnY, dlW, btnH);
            _btnInstallRect = new Rectangle(padX + dlW + s(10), btnY, Math.Max(s(120), Width - padX * 2 - dlW - s(10)), btnH);

            NativeUiHelpers.FillRoundedRect(g, _btnDownloadSelRect, s(10), _hoverDownload ? _p.AccentHover : _p.Accent);
            TextRenderer.DrawText(g, $"Download Selected ({_needDownload})", fBtn, _btnDownloadSelRect, _p.MintButtonText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
        else
        {
            _btnDownloadSelRect = Rectangle.Empty;
            _btnInstallRect = new Rectangle(padX, btnY, Math.Max(s(120), Width - padX * 2), btnH);
        }

        Color btnFill = _installing ? _p.SurfaceAltBg : (_hoverInstall ? _p.MintHover : _p.Mint);
        Color btnFg = _installing ? _p.TextSecondary : _p.MintButtonText;
        NativeUiHelpers.FillRoundedRect(g, _btnInstallRect, s(10), btnFill);

        string label = _installing ? "Installing on Device..." : "Install on Device";
        var labelSz = TextRenderer.MeasureText(label, fBtn);
        int iconW = s(22);
        int totalW = iconW + labelSz.Width;
        int startX = _btnInstallRect.X + (_btnInstallRect.Width - totalW) / 2;
        int centerY = _btnInstallRect.Y + _btnInstallRect.Height / 2;

        using (var pen = new Pen(btnFg, 1.6f))
        {
            g.DrawRectangle(pen, startX, centerY - s(7), s(15), s(11));
            g.DrawLine(pen, startX + s(7), centerY - s(4), startX + s(7), centerY + s(1));
            g.DrawLine(pen, startX + s(5), centerY - s(1), startX + s(7), centerY + s(1));
            g.DrawLine(pen, startX + s(9), centerY - s(1), startX + s(7), centerY + s(1));
            g.DrawLine(pen, startX + s(4), centerY + s(7), startX + s(11), centerY + s(7));
        }
        TextRenderer.DrawText(g, label, fBtn, new Rectangle(startX + iconW, _btnInstallRect.Y, labelSz.Width + s(6), _btnInstallRect.Height), btnFg, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool hi = _btnInstallRect.Contains(e.Location) && !_installing;
        bool hd = _btnDownloadSelRect.Contains(e.Location) && !_installing;
        if (hi != _hoverInstall || hd != _hoverDownload) { _hoverInstall = hi; _hoverDownload = hd; Invalidate(); }
        Cursor = (hi || hd) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (_hoverInstall || _hoverDownload) { _hoverInstall = false; _hoverDownload = false; Invalidate(); }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (_btnDownloadSelRect.Contains(e.Location) && !_installing)
            DownloadSelectedClicked?.Invoke(this, EventArgs.Empty);
        else if (_btnInstallRect.Contains(e.Location) && !_installing)
            InstallClicked?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>
/// Single-control scrollable rounded category cards canvas with per-package MB/GB size badges,
/// inline colored progress bars directly under active download/install rows, and inline Pause/Resume/Cancel controls.
/// </summary>
internal sealed class ModernCategoryCardsCanvas : Control
{
    private int CardRadius => NativeUiHelpers.S(this, 14);
    private int CardGap => NativeUiHelpers.S(this, 14);
    private int CardHeaderHeight => NativeUiHelpers.S(this, 48);
    private int OverlapBannerHeight => NativeUiHelpers.S(this, 28);
    private int BaseRowHeight => NativeUiHelpers.S(this, 44);
    private int ProgressBarExtraHeight => NativeUiHelpers.S(this, 44);
    private int CardBottomPad => NativeUiHelpers.S(this, 10);
    private int ScrollbarWidth => NativeUiHelpers.S(this, 8);

    private static readonly Color VerifyingPurple = Color.FromArgb(167, 139, 250);

    private ThemePalette _p;
    private List<CategoryCardModel> _groups = new();
    private int _scrollY;
    private int _totalContentHeight;
    private Point _mousePos = new(-999, -999);
    private bool _draggingScrollbar;
    private int _dragStartY;
    private int _dragStartScroll;

    private readonly List<HitTarget> _hits = new();

    public event EventHandler<string>? TogglePackageSelection;
    public event EventHandler<PackageCategory>? ToggleCategoryCollapse;
    public event EventHandler<PackageCategory>? SelectDownloadedInCategory;
    public event EventHandler<PackageCategory>? DownloadMissingInCategory;
    public event EventHandler<PackageCategory>? DownloadSelectedInCategory;
    public event EventHandler<PackageCategory>? DeselectCategory;
    public event EventHandler<PackageManifest>? QuickDownloadPackage;
    public event EventHandler<string>? PauseDownloadTask;
    public event EventHandler<string>? ResumeDownloadTask;
    public event EventHandler<string>? CancelDownloadTask;
    public event EventHandler<PackageManifest>? OpenPackageDetails;

    private readonly record struct HitTarget(Rectangle Bounds, HitKind Kind, object Payload);
    private enum HitKind
    {
        CategoryHeader, CatSelectDownloaded, CatDownloadMissing, CatDownloadSelected, CatDeselect,
        AppToggleRow, AppQuickDownload, AppPauseTask, AppResumeTask, AppCancelTask, AppDetails
    }

    public ModernCategoryCardsCanvas(ThemePalette p)
    {
        _p = p;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }

    public void ApplyTheme(ThemePalette p) { _p = p; Invalidate(); }

    public void SetGroups(List<CategoryCardModel> groups)
    {
        _groups = groups;
        RecalcTotalHeight();
        ClampScroll();
        Invalidate();
    }

    private int GetRowHeight(AppRowModel app) =>
        app.ProgressBar != null ? BaseRowHeight + ProgressBarExtraHeight : BaseRowHeight;

    private int GetGroupTotalHeight(CategoryCardModel grp)
    {
        int warnH = !string.IsNullOrEmpty(grp.OverlapWarningText) ? OverlapBannerHeight : 0;
        int rowsH = grp.IsCollapsed ? 4 : grp.Rows.Sum(GetRowHeight) + CardBottomPad;
        return warnH + CardHeaderHeight + rowsH;
    }

    private void RecalcTotalHeight()
    {
        int h = 2;
        foreach (var grp in _groups)
        {
            h += GetGroupTotalHeight(grp) + CardGap;
        }
        _totalContentHeight = Math.Max(h, 20);
    }

    private void ClampScroll()
    {
        int maxScroll = Math.Max(0, _totalContentHeight - Height);
        _scrollY = Math.Clamp(_scrollY, 0, maxScroll);
    }

    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); ClampScroll(); }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        _scrollY -= e.Delta / 2;
        ClampScroll();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(_p.WindowBg);
        _hits.Clear();

        if (_groups.Count == 0)
        {
            using var fEmpty = new Font("Segoe UI", 10.5f);
            TextRenderer.DrawText(g, "No applications match your current search or filter.", fEmpty, new Rectangle(0, 40, Width, 40), _p.TextSecondary, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            return;
        }

        int s(int px) => NativeUiHelpers.S(this, px);
        int cardW = Width - ScrollbarWidth - s(10);
        int y = -_scrollY + s(2);

        using var fCat = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        using var fApp = new Font("Segoe UI", 9.6f);
        using var fMeta = new Font("Segoe UI", 8.2f);
        using var fPill = new Font("Segoe UI", 8.1f, FontStyle.Bold);

        foreach (var grp in _groups)
        {
            int warnH = !string.IsNullOrEmpty(grp.OverlapWarningText) ? OverlapBannerHeight : 0;
            int cardH = CardHeaderHeight + (grp.IsCollapsed ? s(4) : grp.Rows.Sum(GetRowHeight) + CardBottomPad);
            int totalH = warnH + cardH;
            if (y + totalH < -20) { y += totalH + CardGap; continue; }
            if (y > Height + 20) break;

            // Inline red warning text directly above the category card when 2+ overlapping apps are selected!
            if (warnH > 0)
            {
                var warnRect = new Rectangle(s(6), y + s(2), cardW - s(12), OverlapBannerHeight - s(4));
                TextRenderer.DrawText(g, grp.OverlapWarningText!, fPill, warnRect, _p.Danger, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                y += warnH;
            }

            var cardRect = new Rectangle(0, y, cardW, cardH);
            NativeUiHelpers.FillRoundedRect(g, cardRect, CardRadius, _p.SurfaceBg, warnH > 0 ? _p.Danger : _p.Border);

            string chev = grp.IsCollapsed ? "▸" : "▾";
            var catTitleRect = new Rectangle(s(18), y, Math.Max(s(180), cardW / 2), CardHeaderHeight);
            TextRenderer.DrawText(g, $"{chev}  {grp.Title}", fCat, catTitleRect, _p.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            int rx = cardW - s(16);
            bool hasOverlap = warnH > 0;
            string selStr = $"{grp.SelectedCount} selected";
            var selSz = TextRenderer.MeasureText(selStr, fMeta);
            Color selColor = hasOverlap ? _p.Danger : (grp.SelectedCount > 0 ? _p.Mint : _p.TextSecondary);
            TextRenderer.DrawText(g, selStr, fMeta, new Rectangle(rx - selSz.Width, y, selSz.Width, CardHeaderHeight), selColor, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            rx -= selSz.Width + s(14);

            int hdrPillH = s(25);
            int hdrPillY = y + (CardHeaderHeight - hdrPillH) / 2;
            if (cardW > s(620))
            {
                if (grp.SelectedCount > 0)
                {
                    int wClr = TextRenderer.MeasureText("Clear", fMeta).Width + s(18);
                    var rcClr = new Rectangle(rx - wClr, hdrPillY, wClr, hdrPillH);
                    DrawMiniHeaderAction(g, rcClr, "Clear", fMeta);
                    _hits.Add(new HitTarget(rcClr, HitKind.CatDeselect, grp.Category));
                    rx -= wClr + s(6);

                    int wDlSel = TextRenderer.MeasureText("Download Sel", fMeta).Width + s(18);
                    var rcDlSel = new Rectangle(rx - wDlSel, hdrPillY, wDlSel, hdrPillH);
                    DrawMiniHeaderAction(g, rcDlSel, "Download Sel", fMeta);
                    _hits.Add(new HitTarget(rcDlSel, HitKind.CatDownloadSelected, grp.Category));
                    rx -= wDlSel + s(6);
                }
                if (grp.PendingCount > 0)
                {
                    string lblMiss = $"Get Missing ({grp.PendingCount})";
                    int wMiss = TextRenderer.MeasureText(lblMiss, fMeta).Width + s(18);
                    var rcDlMiss = new Rectangle(rx - wMiss, hdrPillY, wMiss, hdrPillH);
                    DrawMiniHeaderAction(g, rcDlMiss, lblMiss, fMeta);
                    _hits.Add(new HitTarget(rcDlMiss, HitKind.CatDownloadMissing, grp.Category));
                    rx -= wMiss + s(6);
                }
                if (grp.DownloadedCount > 0)
                {
                    string lblReady = $"Select Ready ({grp.DownloadedCount})";
                    int wReady = TextRenderer.MeasureText(lblReady, fMeta).Width + s(18);
                    var rcSelDl = new Rectangle(rx - wReady, hdrPillY, wReady, hdrPillH);
                    DrawMiniHeaderAction(g, rcSelDl, lblReady, fMeta);
                    _hits.Add(new HitTarget(rcSelDl, HitKind.CatSelectDownloaded, grp.Category));
                    rx -= wReady + s(6);
                }
            }

            _hits.Add(new HitTarget(new Rectangle(s(10), y + s(4), Math.Max(s(140), rx - s(16)), CardHeaderHeight - s(8)), HitKind.CategoryHeader, grp.Category));

            if (!grp.IsCollapsed)
            {
                int rowY = y + CardHeaderHeight;
                int pillH = s(26);
                int circleSz = s(18);

                foreach (var app in grp.Rows)
                {
                    int rH = GetRowHeight(app);
                    var rowRect = new Rectangle(s(10), rowY, cardW - s(20), rH - s(2));
                    bool hovered = rowRect.Contains(_mousePos);
                    if (hovered)
                        NativeUiHelpers.FillRoundedRect(g, rowRect, s(8), _p.GridRowHover);

                    int rowCenterY = rowY + (BaseRowHeight - circleSz) / 2;
                    NativeUiHelpers.DrawCheckCircle(g, new Rectangle(s(22), rowCenterY, circleSz, circleSz), app.IsSelected, _p);

                    int pillY = rowY + (BaseRowHeight - pillH) / 2;
                    int ax = cardW - s(18);

                    // Details pill (dynamically measured!)
                    int wDet = TextRenderer.MeasureText("Details", fMeta).Width + s(18);
                    var rcDet = new Rectangle(ax - wDet, pillY, wDet, pillH);
                    NativeUiHelpers.DrawPill(g, rcDet, "Details", fMeta, hovered ? _p.SurfaceAltBg : _p.SurfaceBg, _p.TextSecondary);
                    _hits.Add(new HitTarget(rcDet, HitKind.AppDetails, app.Manifest));
                    ax -= wDet + s(6);

                    // Inline Pause / Resume / Cancel controls (dynamically measured!)
                    if (app.ActiveDownloadTask != null)
                    {
                        var st = app.ActiveDownloadTask.Status;
                        if (st is DownloadStatus.Downloading or DownloadStatus.Resolving or DownloadStatus.Queued)
                        {
                            int wCan = TextRenderer.MeasureText("Cancel", fMeta).Width + s(18);
                            var rcCan = new Rectangle(ax - wCan, pillY, wCan, pillH);
                            NativeUiHelpers.DrawPill(g, rcCan, "Cancel", fMeta, _p.DangerSoftBg, _p.Danger);
                            _hits.Add(new HitTarget(rcCan, HitKind.AppCancelTask, app.ActiveDownloadTask.TaskId));
                            ax -= wCan + s(6);

                            int wPau = TextRenderer.MeasureText("Pause", fMeta).Width + s(18);
                            var rcPau = new Rectangle(ax - wPau, pillY, wPau, pillH);
                            NativeUiHelpers.DrawPill(g, rcPau, "Pause", fMeta, _p.WarningSoftBg, _p.Warning);
                            _hits.Add(new HitTarget(rcPau, HitKind.AppPauseTask, app.ActiveDownloadTask.TaskId));
                            ax -= wPau + s(6);
                        }
                        else if (st is DownloadStatus.Paused or DownloadStatus.Failed)
                        {
                            int wCan = TextRenderer.MeasureText("Cancel", fMeta).Width + s(18);
                            var rcCan = new Rectangle(ax - wCan, pillY, wCan, pillH);
                            NativeUiHelpers.DrawPill(g, rcCan, "Cancel", fMeta, _p.DangerSoftBg, _p.Danger);
                            _hits.Add(new HitTarget(rcCan, HitKind.AppCancelTask, app.ActiveDownloadTask.TaskId));
                            ax -= wCan + s(6);

                            string actLabel = st == DownloadStatus.Paused ? "Resume" : "Retry";
                            int wRes = TextRenderer.MeasureText(actLabel, fPill).Width + s(18);
                            var rcRes = new Rectangle(ax - wRes, pillY, wRes, pillH);
                            NativeUiHelpers.DrawPill(g, rcRes, actLabel, fPill, _p.AccentSoftBg, _p.Accent);
                            _hits.Add(new HitTarget(rcRes, HitKind.AppResumeTask, app.ActiveDownloadTask.TaskId));
                            ax -= wRes + s(6);
                        }
                    }

                    // Download Status Pill
                    var (dlText, dlBg, dlFg) = StyleDownloadPill(app);
                    int dlW = TextRenderer.MeasureText(dlText, fPill).Width + s(20);
                    var rcDl = new Rectangle(ax - dlW, pillY, dlW, pillH);
                    NativeUiHelpers.DrawPill(g, rcDl, dlText, fPill, dlBg, dlFg);
                    if (app.DownloadBadge is UnifiedDownloadBadge.NotDownloaded or UnifiedDownloadBadge.UpdateAvailable)
                        _hits.Add(new HitTarget(rcDl, HitKind.AppQuickDownload, app.Manifest));
                    ax -= dlW + s(8);

                    // Independent Install Status Pill
                    if (app.InstallBadge != UnifiedInstallBadge.NotInstalled)
                    {
                        var (inText, inBg, inFg) = StyleInstallPill(app.InstallBadge);
                        int inW = TextRenderer.MeasureText(inText, fPill).Width + s(18);
                        var rcIn = new Rectangle(ax - inW, pillY, inW, pillH);
                        NativeUiHelpers.DrawPill(g, rcIn, inText, fPill, inBg, inFg);
                        ax -= inW + s(8);
                    }

                    // Package Size Badge (MB / GB)
                    int szW = TextRenderer.MeasureText(app.SizeText, fMeta).Width + s(18);
                    var rcSize = new Rectangle(ax - szW, pillY, szW, pillH);
                    NativeUiHelpers.DrawPill(g, rcSize, app.SizeText, fMeta, _p.SurfaceAltBg, app.IsEstimatedSize ? _p.TextSecondary : _p.TextPrimary);
                    ax -= szW + s(10);

                    // App Name + optional version bounded strictly to remaining left width (NEVER collides with pills!)
                    int nameX = s(52);
                    int availNameW = Math.Max(s(100), ax - nameX);
                    var nameSz = TextRenderer.MeasureText(app.Manifest.Name, fApp);
                    var nameRect = new Rectangle(nameX, rowY, Math.Min(nameSz.Width + s(4), availNameW), BaseRowHeight);
                    TextRenderer.DrawText(g, app.Manifest.Name, fApp, nameRect, _p.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    int verX = nameX + nameSz.Width + s(8);
                    int availVerW = ax - verX;
                    if (availVerW > s(55))
                    {
                        TextRenderer.DrawText(g, $"v{app.VersionText}", fMeta, new Rectangle(verX, rowY, availVerW, BaseRowHeight), _p.TextSecondary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }

                    _hits.Add(new HitTarget(new Rectangle(s(12), rowY, Math.Max(s(100), ax - s(16)), BaseRowHeight - s(2)), HitKind.AppToggleRow, app.Manifest));

                    // --- COLOR-CODED PROGRESS BAR DIRECTLY UNDER THE PACKAGE ROW ---
                    if (app.ProgressBar != null)
                    {
                        var pb = app.ProgressBar;
                        Color barColor = pb.Kind switch
                        {
                            ProgressBarKind.Downloading => _p.Accent,          // Blue
                            ProgressBarKind.Paused => _p.Warning,              // Amber
                            ProgressBarKind.Verifying => VerifyingPurple,      // Purple
                            ProgressBarKind.Installing => _p.Mint,             // Mint Green
                            ProgressBarKind.InstallComplete => _p.Mint,        // Mint Green
                            ProgressBarKind.Failed => _p.Danger,               // Coral Red
                            _ => _p.Accent
                        };

                        int barX = s(52);
                        int barW = Math.Max(s(120), cardW - s(76));
                        int barH = s(6);
                        int trackY = rowY + BaseRowHeight + s(2);

                        var trackRect = new Rectangle(barX, trackY, barW, barH);
                        NativeUiHelpers.FillRoundedRect(g, trackRect, Math.Max(2, barH / 2), _p.SurfaceAltBg);

                        double clampedPct = Math.Clamp(pb.Percent, 0, 100);
                        int fillW = (int)Math.Round(barW * (clampedPct / 100.0));
                        if (fillW > barH)
                            NativeUiHelpers.FillRoundedRect(g, new Rectangle(barX, trackY, fillW, barH), Math.Max(2, barH / 2), barColor);

                        int capH = ProgressBarExtraHeight - barH - s(8);
                        var capRect = new Rectangle(barX, trackY + barH + s(3), barW, Math.Max(s(22), capH));
                        TextRenderer.DrawText(g, pb.Caption, fMeta, capRect, barColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }

                    rowY += rH;
                }
            }

            y += cardH + CardGap;
        }

        // Slim Dark Scrollbar
        if (_totalContentHeight > Height)
        {
            var track = new Rectangle(Width - ScrollbarWidth - 2, 2, ScrollbarWidth, Height - 4);
            NativeUiHelpers.FillRoundedRect(g, track, 4, _p.SurfaceBg);
            int thumbH = Math.Max(36, (int)((double)Height / _totalContentHeight * track.Height));
            int maxScroll = _totalContentHeight - Height;
            int thumbY = track.Y + (int)((double)_scrollY / maxScroll * (track.Height - thumbH));
            NativeUiHelpers.FillRoundedRect(g, new Rectangle(track.X, thumbY, track.Width, thumbH), 4, _p.Border);
        }
    }

    private void DrawMiniHeaderAction(Graphics g, Rectangle rc, string text, Font font)
    {
        bool hov = rc.Contains(_mousePos);
        NativeUiHelpers.DrawPill(g, rc, text, font, hov ? _p.NavActiveBg : _p.SurfaceAltBg, hov ? _p.TextPrimary : _p.TextSecondary);
    }

    private (string Text, Color Bg, Color Fg) StyleDownloadPill(AppRowModel app) => app.DownloadBadge switch
    {
        UnifiedDownloadBadge.Downloaded => ("Downloaded", _p.MintSoftBg, _p.Mint),
        UnifiedDownloadBadge.Downloading => (app.DownloadPercent.HasValue ? $"{app.DownloadPercent.Value:0}%" : "Downloading", _p.AccentSoftBg, _p.Accent),
        UnifiedDownloadBadge.Paused => ("Paused", _p.WarningSoftBg, _p.Warning),
        UnifiedDownloadBadge.VerificationFailed => ("Verify Failed", _p.DangerSoftBg, _p.Danger),
        UnifiedDownloadBadge.UpdateAvailable => ("Update Ready", _p.AccentSoftBg, _p.Accent),
        _ => (app.IsManualVendor ? "Import" : "Download", _p.WarningSoftBg, _p.Warning)
    };

    private (string Text, Color Bg, Color Fg) StyleInstallPill(UnifiedInstallBadge b) => b switch
    {
        UnifiedInstallBadge.Installed or UnifiedInstallBadge.AlreadyInstalled => ("Installed", _p.MintSoftBg, _p.Mint),
        UnifiedInstallBadge.Installing => ("Installing", _p.MintSoftBg, _p.Mint),
        UnifiedInstallBadge.RebootRequired => ("Reboot Req", _p.WarningSoftBg, _p.Warning),
        UnifiedInstallBadge.ActivationRequired => ("Activate", _p.WarningSoftBg, _p.Warning),
        UnifiedInstallBadge.Failed => ("Failed", _p.DangerSoftBg, _p.Danger),
        _ => ("Not Installed", _p.SurfaceAltBg, _p.TextSecondary)
    };

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (_totalContentHeight > Height && e.X >= Width - ScrollbarWidth - 8)
        {
            _draggingScrollbar = true;
            _dragStartY = e.Y;
            _dragStartScroll = _scrollY;
            Capture = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _mousePos = e.Location;
        if (_draggingScrollbar)
        {
            int maxScroll = Math.Max(1, _totalContentHeight - Height);
            double ratio = (double)_totalContentHeight / Math.Max(1, Height);
            _scrollY = Math.Clamp(_dragStartScroll + (int)((e.Y - _dragStartY) * ratio), 0, maxScroll);
            Invalidate();
            return;
        }
        Cursor = _hits.Any(h => h.Bounds.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_draggingScrollbar) { _draggingScrollbar = false; Capture = false; }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _mousePos = new Point(-999, -999);
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;

        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            var h = _hits[i];
            if (!h.Bounds.Contains(e.Location)) continue;

            switch (h.Kind)
            {
                case HitKind.CategoryHeader: ToggleCategoryCollapse?.Invoke(this, (PackageCategory)h.Payload); return;
                case HitKind.CatSelectDownloaded: SelectDownloadedInCategory?.Invoke(this, (PackageCategory)h.Payload); return;
                case HitKind.CatDownloadMissing: DownloadMissingInCategory?.Invoke(this, (PackageCategory)h.Payload); return;
                case HitKind.CatDownloadSelected: DownloadSelectedInCategory?.Invoke(this, (PackageCategory)h.Payload); return;
                case HitKind.CatDeselect: DeselectCategory?.Invoke(this, (PackageCategory)h.Payload); return;
                case HitKind.AppPauseTask: PauseDownloadTask?.Invoke(this, (string)h.Payload); return;
                case HitKind.AppResumeTask: ResumeDownloadTask?.Invoke(this, (string)h.Payload); return;
                case HitKind.AppCancelTask: CancelDownloadTask?.Invoke(this, (string)h.Payload); return;
                case HitKind.AppQuickDownload: QuickDownloadPackage?.Invoke(this, (PackageManifest)h.Payload); return;
                case HitKind.AppDetails: OpenPackageDetails?.Invoke(this, (PackageManifest)h.Payload); return;
                case HitKind.AppToggleRow: TogglePackageSelection?.Invoke(this, ((PackageManifest)h.Payload).Id); return;
            }
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        foreach (var h in _hits)
        {
            if (h.Kind == HitKind.AppToggleRow && h.Bounds.Contains(e.Location))
            {
                OpenPackageDetails?.Invoke(this, (PackageManifest)h.Payload);
                return;
            }
        }
    }
}
