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
        Padding = new Padding(26, 8, 26, 16);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 134)); // 0: Hero summary card + progress bar
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // 1: Section title + search + filter pills
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));  // 2: Rounded category cards canvas (with inline bars)
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 108)); // 3: Bottom rounded Install / Download footer card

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
        _txtSearch.Width = 220;
        _txtSearch.BorderStyle = BorderStyle.FixedSingle;
        _txtSearch.Font = new Font("Segoe UI", 9.2f);
        _txtSearch.PlaceholderText = "Search apps or categories...";
        _txtSearch.Margin = new Padding(0, 2, 10, 2);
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
                Height = 27,
                Padding = new Padding(8, 0, 8, 0),
                Margin = new Padding(0, 1, 6, 1),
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

        var card = new Rectangle(0, 0, Width - 1, Height - 1);
        NativeUiHelpers.FillRoundedRect(g, card, 14, _p.SurfaceBg, _p.Border);

        using var fTitle = new Font("Segoe UI", 11f, FontStyle.Bold);
        using var fNum = new Font("Segoe UI", 18f, FontStyle.Bold);
        using var fLbl = new Font("Segoe UI", 8.8f);
        using var fMini = new Font("Segoe UI", 8.4f, FontStyle.Bold);

        string titleText = _activeDownloads > 0 ? $"Software library  •  {_activeDownloads} active transfer(s)" : "Software library";
        TextRenderer.DrawText(g, titleText, fTitle, new Point(20, 14), _p.TextPrimary, TextFormatFlags.NoPrefix);

        int rx = Width - 18;
        _rcRescan = new Rectangle(rx - 86, 12, 86, 24);
        NativeUiHelpers.DrawPill(g, _rcRescan, "Rescan PC", fMini, _p.SurfaceAltBg, _p.TextSecondary);
        rx -= 94;

        _rcOdt = new Rectangle(rx - 90, 12, 90, 24);
        NativeUiHelpers.DrawPill(g, _rcOdt, "Office ODT", fMini, _p.SurfaceAltBg, _p.TextSecondary);
        rx -= 98;

        if (!_isAdmin)
        {
            _rcAdmin = new Rectangle(rx - 104, 12, 104, 24);
            NativeUiHelpers.DrawPill(g, _rcAdmin, "Run as Admin", fMini, _p.WarningSoftBg, _p.Warning);
        }
        else _rcAdmin = Rectangle.Empty;

        int colW = Math.Max(140, (Width - 40) / 3);
        DrawStat(g, 20, 44, _available.ToString(), "Available", _p.TextPrimary, fNum, fLbl);
        DrawStat(g, 20 + colW, 44, _downloaded.ToString(), "Downloaded", _p.Mint, fNum, fLbl);
        DrawStat(g, 20 + colW * 2, 44, _pending.ToString(), "Pending", _p.Warning, fNum, fLbl);

        var barBg = new Rectangle(20, Height - 20, Math.Max(40, Width - 40), 7);
        NativeUiHelpers.FillRoundedRect(g, barBg, 3, _p.SurfaceAltBg);
        double pct = _available > 0 ? Math.Clamp((double)_downloaded / _available, 0, 1) : 0;
        int fillW = (int)Math.Round(barBg.Width * pct);
        if (fillW > 6)
            NativeUiHelpers.FillRoundedRect(g, new Rectangle(barBg.X, barBg.Y, fillW, barBg.Height), 3, _p.Mint);
    }

    private void DrawStat(Graphics g, int x, int y, string val, string cap, Color valColor, Font fNum, Font fLbl)
    {
        TextRenderer.DrawText(g, val, fNum, new Point(x, y), valColor, TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, cap, fLbl, new Point(x, y + 36), _p.TextSecondary, TextFormatFlags.NoPrefix);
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

        var card = new Rectangle(0, 0, Width - 1, Height - 1);
        NativeUiHelpers.FillRoundedRect(g, card, 14, _p.SurfaceBg, _p.Border);

        using var fHead = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        using var fSub = new Font("Segoe UI", 9f);
        using var fBtn = new Font("Segoe UI", 10.8f, FontStyle.Bold);

        string sizeSuffix = _selected > 0 ? $"  •  {PackageMetadataHelpers.FormatBytes(_selectedBytes)}" : "";
        string leftText = (_selected == 1 ? "1 application selected" : $"{_selected} applications selected") + sizeSuffix;
        TextRenderer.DrawText(g, leftText, fHead, new Point(18, 12), _p.TextPrimary, TextFormatFlags.NoPrefix);

        string rightText = _installing ? "Installing sequentially..."
            : _selected == 0 ? "Select apps to download or install"
            : _needDownload > 0 ? $"{_needDownload} need downloading first"
            : "Ready to install";
        Color rightColor = _needDownload > 0 ? _p.Warning : (_selected > 0 ? _p.Mint : _p.TextSecondary);
        var sz = TextRenderer.MeasureText(rightText, fSub);
        TextRenderer.DrawText(g, rightText, fSub, new Point(Width - sz.Width - 18, 14), rightColor, TextFormatFlags.NoPrefix);

        // When selected items still need downloading, show a Blue "Download Selected (N)" button beside Mint "Install on Device"
        if (_needDownload > 0 && !_installing)
        {
            int dlW = Math.Min(260, (Width - 44) / 2);
            _btnDownloadSelRect = new Rectangle(16, 44, dlW, 48);
            _btnInstallRect = new Rectangle(16 + dlW + 10, 44, Math.Max(120, Width - 42 - dlW), 48);

            NativeUiHelpers.FillRoundedRect(g, _btnDownloadSelRect, 10, _hoverDownload ? _p.AccentHover : _p.Accent);
            TextRenderer.DrawText(g, $"Download Selected ({_needDownload})", fBtn, _btnDownloadSelRect, _p.MintButtonText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
        else
        {
            _btnDownloadSelRect = Rectangle.Empty;
            _btnInstallRect = new Rectangle(16, 44, Math.Max(120, Width - 32), 48);
        }

        Color btnFill = _installing ? _p.SurfaceAltBg : (_hoverInstall ? _p.MintHover : _p.Mint);
        Color btnFg = _installing ? _p.TextSecondary : _p.MintButtonText;
        NativeUiHelpers.FillRoundedRect(g, _btnInstallRect, 10, btnFill);

        string label = _installing ? "Installing on Device..." : "Install on Device";
        var labelSz = TextRenderer.MeasureText(label, fBtn);
        int totalW = 22 + labelSz.Width;
        int startX = _btnInstallRect.X + (_btnInstallRect.Width - totalW) / 2;
        int centerY = _btnInstallRect.Y + _btnInstallRect.Height / 2;

        using (var pen = new Pen(btnFg, 1.6f))
        {
            g.DrawRectangle(pen, startX, centerY - 7, 15, 11);
            g.DrawLine(pen, startX + 7, centerY - 4, startX + 7, centerY + 1);
            g.DrawLine(pen, startX + 5, centerY - 1, startX + 7, centerY + 1);
            g.DrawLine(pen, startX + 9, centerY - 1, startX + 7, centerY + 1);
            g.DrawLine(pen, startX + 4, centerY + 7, startX + 11, centerY + 7);
        }
        TextRenderer.DrawText(g, label, fBtn, new Rectangle(startX + 22, _btnInstallRect.Y, labelSz.Width + 6, _btnInstallRect.Height), btnFg, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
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
    private const int CardRadius = 14;
    private const int CardGap = 14;
    private const int CardHeaderHeight = 46;
    private const int OverlapBannerHeight = 24;
    private const int BaseRowHeight = 40;
    private const int ProgressBarExtraHeight = 28; // Expands cleanly under row whenever a download or install bar is active!
    private const int CardBottomPad = 10;
    private const int ScrollbarWidth = 8;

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

    private static int GetRowHeight(AppRowModel app) =>
        app.ProgressBar != null ? BaseRowHeight + ProgressBarExtraHeight : BaseRowHeight;

    private static int GetGroupTotalHeight(CategoryCardModel grp)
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

        int cardW = Width - ScrollbarWidth - 10;
        int y = -_scrollY + 2;

        using var fCat = new Font("Segoe UI", 10.8f, FontStyle.Bold);
        using var fApp = new Font("Segoe UI", 9.8f);
        using var fMeta = new Font("Segoe UI", 8.2f);
        using var fPill = new Font("Segoe UI", 8.1f, FontStyle.Bold);

        foreach (var grp in _groups)
        {
            int warnH = !string.IsNullOrEmpty(grp.OverlapWarningText) ? OverlapBannerHeight : 0;
            int cardH = CardHeaderHeight + (grp.IsCollapsed ? 4 : grp.Rows.Sum(GetRowHeight) + CardBottomPad);
            int totalH = warnH + cardH;
            if (y + totalH < -20) { y += totalH + CardGap; continue; }
            if (y > Height + 20) break;

            // Inline red warning text directly above the category card when 2+ overlapping apps are selected!
            if (warnH > 0)
            {
                var warnRect = new Rectangle(6, y + 2, cardW - 12, OverlapBannerHeight - 4);
                TextRenderer.DrawText(g, grp.OverlapWarningText!, fPill, warnRect, _p.Danger, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                y += warnH;
            }

            var cardRect = new Rectangle(0, y, cardW, cardH);
            NativeUiHelpers.FillRoundedRect(g, cardRect, CardRadius, _p.SurfaceBg, warnH > 0 ? _p.Danger : _p.Border);

            string chev = grp.IsCollapsed ? "▸" : "▾";
            TextRenderer.DrawText(g, $"{chev}  {grp.Title}", fCat, new Point(18, y + 13), _p.TextPrimary, TextFormatFlags.NoPrefix);

            int rx = cardW - 16;
            bool hasOverlap = warnH > 0;
            string selStr = $"{grp.SelectedCount} selected";
            var selSz = TextRenderer.MeasureText(selStr, fMeta);
            Color selColor = hasOverlap ? _p.Danger : (grp.SelectedCount > 0 ? _p.Mint : _p.TextSecondary);
            TextRenderer.DrawText(g, selStr, fMeta, new Point(rx - selSz.Width, y + 16), selColor, TextFormatFlags.NoPrefix);
            rx -= selSz.Width + 14;

            if (cardW > 640)
            {
                if (grp.SelectedCount > 0)
                {
                    var rcClr = new Rectangle(rx - 52, y + 12, 52, 22);
                    DrawMiniHeaderAction(g, rcClr, "Clear", fMeta);
                    _hits.Add(new HitTarget(rcClr, HitKind.CatDeselect, grp.Category));
                    rx -= 58;

                    var rcDlSel = new Rectangle(rx - 86, y + 12, 86, 22);
                    DrawMiniHeaderAction(g, rcDlSel, "Download Sel", fMeta);
                    _hits.Add(new HitTarget(rcDlSel, HitKind.CatDownloadSelected, grp.Category));
                    rx -= 92;
                }
                if (grp.PendingCount > 0)
                {
                    var rcDlMiss = new Rectangle(rx - 108, y + 12, 108, 22);
                    DrawMiniHeaderAction(g, rcDlMiss, $"Get Missing ({grp.PendingCount})", fMeta);
                    _hits.Add(new HitTarget(rcDlMiss, HitKind.CatDownloadMissing, grp.Category));
                    rx -= 114;
                }
                if (grp.DownloadedCount > 0)
                {
                    var rcSelDl = new Rectangle(rx - 114, y + 12, 114, 22);
                    DrawMiniHeaderAction(g, rcSelDl, $"Select Ready ({grp.DownloadedCount})", fMeta);
                    _hits.Add(new HitTarget(rcSelDl, HitKind.CatSelectDownloaded, grp.Category));
                    rx -= 120;
                }
            }

            _hits.Add(new HitTarget(new Rectangle(10, y + 4, Math.Max(140, rx - 16), CardHeaderHeight - 8), HitKind.CategoryHeader, grp.Category));

            if (!grp.IsCollapsed)
            {
                int rowY = y + CardHeaderHeight;
                foreach (var app in grp.Rows)
                {
                    int rH = GetRowHeight(app);
                    var rowRect = new Rectangle(10, rowY, cardW - 20, rH - 2);
                    bool hovered = rowRect.Contains(_mousePos);
                    if (hovered)
                        NativeUiHelpers.FillRoundedRect(g, rowRect, 8, _p.GridRowHover);

                    // Selection circle
                    NativeUiHelpers.DrawCheckCircle(g, new Rectangle(22, rowY + 10, 18, 18), app.IsSelected, _p);

                    // App Name + subtle version
                    TextRenderer.DrawText(g, app.Manifest.Name, fApp, new Point(52, rowY + 9), _p.TextPrimary, TextFormatFlags.NoPrefix);
                    var nameSz = TextRenderer.MeasureText(app.Manifest.Name, fApp);

                    // Right-aligned controls & pills
                    int ax = cardW - 18;

                    // Details pill
                    var rcDet = new Rectangle(ax - 54, rowY + 8, 54, 23);
                    NativeUiHelpers.DrawPill(g, rcDet, "Details", fMeta, hovered ? _p.SurfaceAltBg : _p.SurfaceBg, _p.TextSecondary);
                    _hits.Add(new HitTarget(rcDet, HitKind.AppDetails, app.Manifest));
                    ax -= 62;

                    // Inline Pause / Resume / Cancel controls when download is active, paused, or failed!
                    if (app.ActiveDownloadTask != null)
                    {
                        var st = app.ActiveDownloadTask.Status;
                        if (st is DownloadStatus.Downloading or DownloadStatus.Resolving or DownloadStatus.Queued)
                        {
                            var rcCan = new Rectangle(ax - 52, rowY + 8, 52, 23);
                            NativeUiHelpers.DrawPill(g, rcCan, "Cancel", fMeta, _p.DangerSoftBg, _p.Danger);
                            _hits.Add(new HitTarget(rcCan, HitKind.AppCancelTask, app.ActiveDownloadTask.TaskId));
                            ax -= 58;

                            var rcPau = new Rectangle(ax - 50, rowY + 8, 50, 23);
                            NativeUiHelpers.DrawPill(g, rcPau, "Pause", fMeta, _p.WarningSoftBg, _p.Warning);
                            _hits.Add(new HitTarget(rcPau, HitKind.AppPauseTask, app.ActiveDownloadTask.TaskId));
                            ax -= 56;
                        }
                        else if (st is DownloadStatus.Paused or DownloadStatus.Failed)
                        {
                            var rcCan = new Rectangle(ax - 52, rowY + 8, 52, 23);
                            NativeUiHelpers.DrawPill(g, rcCan, "Cancel", fMeta, _p.DangerSoftBg, _p.Danger);
                            _hits.Add(new HitTarget(rcCan, HitKind.AppCancelTask, app.ActiveDownloadTask.TaskId));
                            ax -= 58;

                            string actLabel = st == DownloadStatus.Paused ? "Resume" : "Retry";
                            var rcRes = new Rectangle(ax - 56, rowY + 8, 56, 23);
                            NativeUiHelpers.DrawPill(g, rcRes, actLabel, fPill, _p.AccentSoftBg, _p.Accent);
                            _hits.Add(new HitTarget(rcRes, HitKind.AppResumeTask, app.ActiveDownloadTask.TaskId));
                            ax -= 62;
                        }
                    }

                    // Download Status Pill (clicking "Pending" / "Update Ready" starts download immediately!)
                    var (dlText, dlBg, dlFg) = StyleDownloadPill(app);
                    int dlW = Math.Max(82, TextRenderer.MeasureText(dlText, fPill).Width + 16);
                    var rcDl = new Rectangle(ax - dlW, rowY + 8, dlW, 23);
                    NativeUiHelpers.DrawPill(g, rcDl, dlText, fPill, dlBg, dlFg);
                    if (app.DownloadBadge is UnifiedDownloadBadge.NotDownloaded or UnifiedDownloadBadge.UpdateAvailable)
                        _hits.Add(new HitTarget(rcDl, HitKind.AppQuickDownload, app.Manifest));
                    ax -= dlW + 8;

                    // Independent Install Status Pill (when installed/installing/failed/reboot/activation)
                    if (app.InstallBadge != UnifiedInstallBadge.NotInstalled)
                    {
                        var (inText, inBg, inFg) = StyleInstallPill(app.InstallBadge);
                        int inW = Math.Max(70, TextRenderer.MeasureText(inText, fPill).Width + 14);
                        var rcIn = new Rectangle(ax - inW, rowY + 8, inW, 23);
                        NativeUiHelpers.DrawPill(g, rcIn, inText, fPill, inBg, inFg);
                        ax -= inW + 8;
                    }

                    // Package Size Badge (exact MB/GB on disk or ~MB/GB estimated!)
                    int szW = Math.Max(64, TextRenderer.MeasureText(app.SizeText, fMeta).Width + 14);
                    var rcSize = new Rectangle(ax - szW, rowY + 8, szW, 23);
                    NativeUiHelpers.DrawPill(g, rcSize, app.SizeText, fMeta, _p.SurfaceAltBg, app.IsEstimatedSize ? _p.TextSecondary : _p.TextPrimary);
                    ax -= szW + 8;

                    // Subtle version after name if there's clean breathing room
                    int verX = 56 + nameSz.Width;
                    if (verX + 80 < ax)
                        TextRenderer.DrawText(g, $"v{app.VersionText}", fMeta, new Point(verX, rowY + 12), _p.TextSecondary, TextFormatFlags.NoPrefix);

                    // Left click region toggles selection circle
                    _hits.Add(new HitTarget(new Rectangle(12, rowY, Math.Max(100, ax - 16), BaseRowHeight - 2), HitKind.AppToggleRow, app.Manifest));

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

                        int barX = 52;
                        int barW = Math.Max(120, cardW - 76);
                        int trackY = rowY + BaseRowHeight - 2;

                        // Smooth rounded progress track + colored fill
                        var trackRect = new Rectangle(barX, trackY, barW, 6);
                        NativeUiHelpers.FillRoundedRect(g, trackRect, 3, _p.SurfaceAltBg);

                        double clampedPct = Math.Clamp(pb.Percent, 0, 100);
                        int fillW = (int)Math.Round(barW * (clampedPct / 100.0));
                        if (fillW > 5)
                            NativeUiHelpers.FillRoundedRect(g, new Rectangle(barX, trackY, fillW, 6), 3, barColor);

                        // Caption directly below the colored bar
                        var capRect = new Rectangle(barX, trackY + 7, barW, 16);
                        TextRenderer.DrawText(g, pb.Caption, fMeta, capRect, barColor, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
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
