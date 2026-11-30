using System.Diagnostics;
using NepiDeploy.App.Dialogs;
using NepiDeploy.App.Theme;
using NepiDeploy.Catalog;
using NepiDeploy.Core;
using NepiDeploy.Core.Models;

namespace NepiDeploy.App.Views;

/// <summary>
/// Full Software Catalog browser with virtualized list, 15 category filters, architecture/language/edition selection,
/// license warnings, offline-ready indicators, retained version selector, local installer import, and type-aware actions.
/// </summary>
public sealed class CatalogView : UserControl, IRefreshableView
{
    private readonly AppServices _svc;
    private ThemePalette _palette;

    private readonly TextBox _txtSearch = new();
    private readonly ComboBox _cmbCategory = new();
    private readonly ComboBox _cmbArch = new();
    private readonly ComboBox _cmbLang = new();
    private readonly CheckBox _chkOfflineOnly = new();
    private readonly CheckBox _chkCommercialSafe = new();
    private readonly DoubleBufferedListView _lvCatalog = new();
    private readonly HashSet<string> _checkedIds = new(StringComparer.OrdinalIgnoreCase);

    // Detail inspector controls
    private readonly Panel _detailPanel = new();
    private readonly Label _lblPkgTitle = new();
    private readonly Label _lblPkgMeta = new();
    private readonly Label _lblLicenseBanner = new();
    private readonly ComboBox _cmbVariant = new();
    private readonly ComboBox _cmbEdition = new();
    private readonly ComboBox _cmbDownloadedVersion = new();
    private readonly RichTextBox _rtbDetails = new();
    private readonly Button _btnPrimaryAction;
    private readonly Button _btnDownloadOne;
    private readonly Button _btnCheckUpdate;
    private readonly Button _btnImportLocal;
    private readonly Button _btnAddQueue;
    private readonly Button _btnOpenSource;
    private readonly Button _btnMountIso;

    // Toolbar bulk buttons
    private readonly Button _btnDownloadSelected;
    private readonly Button _btnQueueSelected;

    private List<PackageManifest> _filtered = new();
    private Dictionary<string, List<DownloadedPackageRecord>> _downloadedByPkg = new(StringComparer.OrdinalIgnoreCase);
    private PackageManifest? _selectedManifest;

    public CatalogView(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        _palette = palette;
        Dock = DockStyle.Fill;
        Padding = new Padding(16);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Filter bar
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Bulk actions bar
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // Split: Virtual ListView + Inspector

        // 1. Filter bar
        var filterFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 6) };
        _txtSearch.Width = 220;
        _txtSearch.PlaceholderText = "Search packages, publisher...";
        _txtSearch.TextChanged += (_, _) => ApplyFilter();

        _cmbCategory.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbCategory.Width = 195;
        _cmbCategory.Items.Add("All Categories");
        foreach (PackageCategory cat in Enum.GetValues<PackageCategory>())
            _cmbCategory.Items.Add(PackageMetadataHelpers.CategoryDisplayName(cat));
        _cmbCategory.SelectedIndex = 0;
        _cmbCategory.SelectedIndexChanged += (_, _) => ApplyFilter();

        _cmbArch.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbArch.Width = 95;
        _cmbArch.Items.AddRange(new object[] { "All Arch", "X64", "X86", "Arm64", "Android" });
        _cmbArch.SelectedIndex = 0;
        _cmbArch.SelectedIndexChanged += (_, _) => ApplyFilter();

        _cmbLang.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbLang.Width = 90;
        _cmbLang.Items.AddRange(new object[] { "All", "en-US", "es-ES", "fr-FR", "de-DE", "pt-BR", "ar-SA", "tr-TR", "Multi" });
        _cmbLang.SelectedIndex = 0;
        _cmbLang.SelectedIndexChanged += (_, _) => ApplyFilter();

        _chkOfflineOnly.Text = "Offline-Ready Only";
        _chkOfflineOnly.AutoSize = true;
        _chkOfflineOnly.Padding = new Padding(6, 4, 0, 0);
        _chkOfflineOnly.CheckedChanged += (_, _) => ApplyFilter();

        _chkCommercialSafe.Text = "Commercial-Safe";
        _chkCommercialSafe.AutoSize = true;
        _chkCommercialSafe.Padding = new Padding(6, 4, 0, 0);
        _chkCommercialSafe.CheckedChanged += (_, _) => ApplyFilter();

        filterFlow.Controls.AddRange(new Control[] { _txtSearch, _cmbCategory, _cmbArch, _cmbLang, _chkOfflineOnly, _chkCommercialSafe });
        root.Controls.Add(filterFlow, 0, 0);

        // 2. Bulk selection & action bar
        var bulkFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 8) };
        _btnDownloadSelected = NativeUiHelpers.CreateStyledButton("Download Selected", palette, primary: true);
        _btnDownloadSelected.Click += (_, _) => DownloadSelectedPackages();

        _btnQueueSelected = NativeUiHelpers.CreateStyledButton("Add Selected to Queue", palette);
        _btnQueueSelected.Click += (_, _) => QueueSelectedPackages();

        var btnSelectAll = NativeUiHelpers.CreateStyledButton("Select All", palette);
        btnSelectAll.Click += (_, _) => { foreach (var m in _filtered) _checkedIds.Add(m.Id); _lvCatalog.Invalidate(); };

        var btnClearSel = NativeUiHelpers.CreateStyledButton("Clear Selection", palette);
        btnClearSel.Click += (_, _) => { _checkedIds.Clear(); _lvCatalog.Invalidate(); };

        var btnOfficeBuilder = NativeUiHelpers.CreateStyledButton("Office ODT Builder", palette);
        btnOfficeBuilder.Click += (_, _) => { using var dlg = new OfficeDeploymentDialog(_svc, _palette); dlg.ShowDialog(this); RefreshView(); };

        bulkFlow.Controls.AddRange(new Control[] { _btnDownloadSelected, _btnQueueSelected, btnSelectAll, btnClearSel, btnOfficeBuilder });
        root.Controls.Add(bulkFlow, 0, 1);

        // 3. Main split: Virtualized catalog list on left, Detail inspector on right
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterDistance = 640,
            Panel2MinSize = 330
        };

        _lvCatalog.Dock = DockStyle.Fill;
        _lvCatalog.VirtualMode = true;
        _lvCatalog.Columns.Add("[ ]", 34);
        _lvCatalog.Columns.Add("Application", 215);
        _lvCatalog.Columns.Add("Category", 130);
        _lvCatalog.Columns.Add("Type", 105);
        _lvCatalog.Columns.Add("Offline", 95);
        _lvCatalog.Columns.Add("License", 150);
        _lvCatalog.Columns.Add("Version", 105);
        _lvCatalog.RetrieveVirtualItem += LvCatalog_RetrieveVirtualItem;
        _lvCatalog.SelectedIndexChanged += (_, _) => OnSelectionChanged();
        _lvCatalog.MouseClick += LvCatalog_MouseClick;
        split.Panel1.Controls.Add(_lvCatalog);

        // Right Inspector
        _detailPanel.Dock = DockStyle.Fill;
        _detailPanel.Padding = new Padding(12);
        _detailPanel.BorderStyle = BorderStyle.FixedSingle;

        var inspLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6 };
        inspLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Title & meta
        inspLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // License warning
        inspLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Variant/edition/version pickers
        inspLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Type-aware action buttons
        inspLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // Rich description/notes/changelog
        inspLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Official link

        var headStack = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        _lblPkgTitle.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
        _lblPkgTitle.AutoSize = true;
        _lblPkgTitle.Text = "Select a package from the catalog";
        _lblPkgMeta.AutoSize = true;
        headStack.Controls.AddRange(new Control[] { _lblPkgTitle, _lblPkgMeta });
        inspLayout.Controls.Add(headStack, 0, 0);

        _lblLicenseBanner.AutoSize = true;
        _lblLicenseBanner.MaximumSize = new Size(360, 0);
        _lblLicenseBanner.Padding = new Padding(0, 6, 0, 6);
        inspLayout.Controls.Add(_lblLicenseBanner, 0, 1);

        var pickerGrid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = 3 };
        pickerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95));
        pickerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _cmbVariant.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbVariant.Dock = DockStyle.Fill;
        _cmbEdition.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbEdition.Dock = DockStyle.Fill;
        _cmbDownloadedVersion.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbDownloadedVersion.Dock = DockStyle.Fill;

        pickerGrid.Controls.Add(new Label { Text = "Variant/Arch:", AutoSize = true, Padding = new Padding(0, 5, 0, 0) }, 0, 0);
        pickerGrid.Controls.Add(_cmbVariant, 1, 0);
        pickerGrid.Controls.Add(new Label { Text = "Edition:", AutoSize = true, Padding = new Padding(0, 5, 0, 0) }, 0, 1);
        pickerGrid.Controls.Add(_cmbEdition, 1, 1);
        pickerGrid.Controls.Add(new Label { Text = "Offline Copy:", AutoSize = true, Padding = new Padding(0, 5, 0, 0) }, 0, 2);
        pickerGrid.Controls.Add(_cmbDownloadedVersion, 1, 2);
        inspLayout.Controls.Add(pickerGrid, 0, 2);

        var actFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 8, 0, 8) };
        _btnPrimaryAction = NativeUiHelpers.CreateStyledButton("Install", palette, primary: true);
        _btnPrimaryAction.Click += async (_, _) => await RunPrimaryActionAsync();

        _btnDownloadOne = NativeUiHelpers.CreateStyledButton("Download", palette);
        _btnDownloadOne.Click += (_, _) => DownloadCurrentPackage();

        _btnImportLocal = NativeUiHelpers.CreateStyledButton("Import Local", palette);
        _btnImportLocal.Click += async (_, _) => await ImportLocalForCurrentAsync();

        _btnAddQueue = NativeUiHelpers.CreateStyledButton("+ Queue", palette);
        _btnAddQueue.Click += (_, _) => AddCurrentToQueue();

        _btnCheckUpdate = NativeUiHelpers.CreateStyledButton("Check Online", palette);
        _btnCheckUpdate.Click += async (_, _) => await CheckLatestOnlineAsync();

        _btnMountIso = NativeUiHelpers.CreateStyledButton("Mount ISO", palette);
        _btnMountIso.Visible = false;
        _btnMountIso.Click += async (_, _) => await MountCurrentIsoAsync();

        actFlow.Controls.AddRange(new Control[] { _btnPrimaryAction, _btnDownloadOne, _btnImportLocal, _btnAddQueue, _btnCheckUpdate, _btnMountIso });
        inspLayout.Controls.Add(actFlow, 0, 3);

        _rtbDetails.Dock = DockStyle.Fill;
        _rtbDetails.ReadOnly = true;
        _rtbDetails.BorderStyle = BorderStyle.FixedSingle;
        _rtbDetails.Font = new Font("Segoe UI", 9f);
        inspLayout.Controls.Add(_rtbDetails, 0, 4);

        _btnOpenSource = NativeUiHelpers.CreateStyledButton("Open Official Publisher Page", palette);
        _btnOpenSource.Dock = DockStyle.Bottom;
        _btnOpenSource.Click += (_, _) => OpenOfficialUrl();
        inspLayout.Controls.Add(_btnOpenSource, 0, 5);

        _detailPanel.Controls.Add(inspLayout);
        split.Panel2.Controls.Add(_detailPanel);
        root.Controls.Add(split, 0, 2);

        Controls.Add(root);
        ApplyTheme(palette);
    }

    public void RefreshView()
    {
        var lib = _svc.Storage.LoadDownloadedLibrary();
        _downloadedByPkg = lib
            .GroupBy(r => r.PackageId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.DownloadedAtUtc).ToList(), StringComparer.OrdinalIgnoreCase);

        bool online = _svc.Settings.Mode == OperatingMode.PrepareAndDownload;
        _btnDownloadSelected.Enabled = online;
        _btnDownloadOne.Enabled = online;
        _btnCheckUpdate.Enabled = online;

        ApplyFilter();
        if (_selectedManifest != null)
            PopulateInspector(_selectedManifest);
    }

    private void ApplyFilter()
    {
        var q = new CatalogQuery
        {
            SearchText = _txtSearch.Text,
            OnlyOfflineReady = _chkOfflineOnly.Checked,
            OnlyCommercialSafe = _chkCommercialSafe.Checked,
            Language = _cmbLang.SelectedItem?.ToString(),
            Limit = 0
        };

        if (_cmbCategory.SelectedIndex > 0)
            q.Category = (PackageCategory)(_cmbCategory.SelectedIndex - 1);

        if (_cmbArch.SelectedIndex > 0 && Enum.TryParse<ArchitectureType>(_cmbArch.SelectedItem?.ToString(), out var arch))
            q.Architecture = arch;

        _filtered = _svc.Catalog.Query(q, _downloadedByPkg.Keys).ToList();
        _lvCatalog.VirtualListSize = _filtered.Count;
        _lvCatalog.Invalidate();
    }

    private void LvCatalog_RetrieveVirtualItem(object? sender, RetrieveVirtualItemEventArgs e)
    {
        var m = _filtered[e.ItemIndex];
        bool isChecked = _checkedIds.Contains(m.Id);
        bool isOfflineReady = _downloadedByPkg.TryGetValue(m.Id, out var copies) && copies.Count > 0;

        var item = new ListViewItem(isChecked ? "[x]" : "[ ]");
        item.SubItems.Add(m.Name);
        item.SubItems.Add(PackageMetadataHelpers.CategoryFolderName(m.Category));
        item.SubItems.Add(m.PackageType.ToString());
        item.SubItems.Add(isOfflineReady ? $"READY ({copies!.Count})" : "Not Stored");
        item.SubItems.Add(PackageMetadataHelpers.LicenseBadgeText(m.License.Classification));
        item.SubItems.Add(isOfflineReady ? copies![0].Version : m.Version);

        item.ForeColor = isOfflineReady ? _palette.Success : _palette.TextPrimary;
        e.Item = item;
    }

    private void LvCatalog_MouseClick(object? sender, MouseEventArgs e)
    {
        var hit = _lvCatalog.HitTest(e.Location);
        if (hit.Item != null && e.X < 36)
        {
            var m = _filtered[hit.Item.Index];
            if (!_checkedIds.Add(m.Id)) _checkedIds.Remove(m.Id);
            _lvCatalog.RedrawItems(hit.Item.Index, hit.Item.Index, false);
        }
    }

    private void OnSelectionChanged()
    {
        if (_lvCatalog.SelectedIndices.Count == 0) return;
        int idx = _lvCatalog.SelectedIndices[0];
        if (idx < 0 || idx >= _filtered.Count) return;
        _selectedManifest = _filtered[idx];
        PopulateInspector(_selectedManifest);
    }

    private void PopulateInspector(PackageManifest m)
    {
        _lblPkgTitle.Text = m.Name;
        _lblPkgMeta.Text = $"{m.Publisher}  |  {m.PackageType}  |  Source: {m.Source.Adapter}";
        _lblPkgMeta.ForeColor = _palette.TextSecondary;

        _lblLicenseBanner.Text = $"License: {PackageMetadataHelpers.LicenseBadgeText(m.License.Classification)} ({m.License.LicenseType})" +
            (m.License.RequiresCommercialWarning ? " — VERIFY COMMERCIAL RIGHTS" : "");
        _lblLicenseBanner.ForeColor = m.License.RequiresCommercialWarning ? _palette.Warning : _palette.Success;

        _cmbVariant.Items.Clear();
        foreach (var v in m.Variants) _cmbVariant.Items.Add(v.DisplayLabel);
        if (_cmbVariant.Items.Count > 0) _cmbVariant.SelectedIndex = 0;

        _cmbEdition.Items.Clear();
        if (m.AvailableEditions.Count > 0)
        {
            foreach (var ed in m.AvailableEditions) _cmbEdition.Items.Add(ed);
            _cmbEdition.SelectedIndex = 0;
            _cmbEdition.Enabled = true;
        }
        else
        {
            _cmbEdition.Items.Add("Standard");
            _cmbEdition.SelectedIndex = 0;
            _cmbEdition.Enabled = false;
        }

        _cmbDownloadedVersion.Items.Clear();
        bool hasOffline = _downloadedByPkg.TryGetValue(m.Id, out var copies) && copies.Count > 0;
        if (hasOffline)
        {
            foreach (var c in copies!)
                _cmbDownloadedVersion.Items.Add($"v{c.Version} [{c.Architecture}] ({PackageMetadataHelpers.FormatBytes(c.FileSizeBytes)})");
            _cmbDownloadedVersion.SelectedIndex = 0;
        }
        else
        {
            _cmbDownloadedVersion.Items.Add("Not downloaded locally");
            _cmbDownloadedVersion.SelectedIndex = 0;
        }

        // Type-aware primary button label — NEVER shows "Install" for ISOs, APKs, portable tools, or benchmarks!
        _btnPrimaryAction.Text = PackageMetadataHelpers.ActionButtonLabel(m.PackageType);
        _btnPrimaryAction.Enabled = hasOffline;
        _btnMountIso.Visible = m.PackageType == PackageType.BootableIso && hasOffline;
        _btnAddQueue.Enabled = hasOffline && m.PackageType is PackageType.ExeInstaller or PackageType.MsiInstaller or PackageType.MsixPackage or PackageType.OfficeDeploymentTool;

        var lines = new List<string>
        {
            m.Description,
            "",
            $"Minimum Windows: {m.MinimumWindowsVersion}",
            $"Offline Capable: {(m.IsOfflineCapable ? "Yes" : "Limited")}",
            $"Activation: {m.ActivationRequirements}"
        };

        if (!string.IsNullOrWhiteSpace(m.OfflineLimitationsNote))
            lines.Add($"Offline Note: {m.OfflineLimitationsNote}");
        if (!string.IsNullOrWhiteSpace(m.License.Notes))
            lines.Add($"License Notes: {m.License.Notes}");
        if (!string.IsNullOrWhiteSpace(m.Source.ImportGuidance))
            lines.Add($"Source Guidance: {m.Source.ImportGuidance}");
        if (m.IsUnsupportedLegacy)
            lines.Add("WARNING: UNSUPPORTED LEGACY RELEASE — No security patches from vendor.");
        if (!string.IsNullOrWhiteSpace(m.SetupInstructions))
        {
            lines.Add("");
            lines.Add(m.SetupInstructions);
        }

        // Companion check (e.g., PdaNet+ Windows + Android APK version sync)
        if (!string.IsNullOrWhiteSpace(m.CompanionPackageId))
        {
            var compManifest = _svc.Catalog.GetById(m.CompanionPackageId);
            var compCopies = _downloadedByPkg.TryGetValue(m.CompanionPackageId, out var cc) ? cc : null;
            lines.Add("");
            lines.Add($"Companion Package: {compManifest?.Name ?? m.CompanionPackageId} -> " +
                (compCopies?.Count > 0 ? $"Downloaded v{compCopies[0].Version}" : "NOT YET DOWNLOADED"));
            if (hasOffline && compCopies?.Count > 0 && !string.Equals(copies![0].Version, compCopies[0].Version, StringComparison.OrdinalIgnoreCase))
                lines.Add("VERSION WARNING: Windows client and Android APK versions differ — update both together for reliable tethering.");
        }

        if (hasOffline)
        {
            var c = copies![0];
            lines.Add("");
            lines.Add($"Stored File: {c.RelativePath}");
            lines.Add($"SHA-256: {c.Sha256 ?? "N/A"} {(c.Sha256MatchedAuthoritative ? "(MATCHED AUTHORITATIVE)" : "")}");
            lines.Add($"Signature: {c.SignatureStatus} ({c.SignerSubject ?? "N/A"})");
        }

        if (!string.IsNullOrWhiteSpace(m.Changelog))
        {
            lines.Add("");
            lines.Add("--- Release Changelog ---");
            lines.Add(m.Changelog);
        }

        _rtbDetails.Text = string.Join(Environment.NewLine, lines);
    }

    private PackageVariant GetSelectedVariant(PackageManifest m)
    {
        if (m.Variants.Count == 0) return m.GetDefaultVariant(_svc.Settings.DefaultArchitecture);
        int idx = Math.Clamp(_cmbVariant.SelectedIndex, 0, m.Variants.Count - 1);
        return m.Variants[idx];
    }

    private DownloadedPackageRecord? GetSelectedDownloadedCopy(PackageManifest m)
    {
        if (!_downloadedByPkg.TryGetValue(m.Id, out var copies) || copies.Count == 0) return null;
        int idx = Math.Clamp(_cmbDownloadedVersion.SelectedIndex, 0, copies.Count - 1);
        return copies[idx];
    }

    private void DownloadCurrentPackage()
    {
        if (_selectedManifest == null) return;
        try
        {
            var variant = GetSelectedVariant(_selectedManifest);
            var lang = _cmbLang.SelectedIndex > 0 ? _cmbLang.SelectedItem?.ToString() : _svc.Settings.DefaultLanguage;
            var ed = _cmbEdition.Enabled ? _cmbEdition.SelectedItem?.ToString() : null;
            _svc.Downloads.EnqueueDownload(_selectedManifest, variant, lang, ed);
            MessageBox.Show(this, $"Queued {_selectedManifest.Name} ({variant.DisplayLabel}) for download. Check the Downloads tab.", "Download Queued", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Download Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void DownloadSelectedPackages()
    {
        if (_checkedIds.Count == 0)
        {
            MessageBox.Show(this, "Check one or more packages in the left column first.", "No Packages Selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int queued = 0;
        foreach (var id in _checkedIds.ToList())
        {
            var m = _svc.Catalog.GetById(id);
            if (m == null) continue;
            try
            {
                _svc.Downloads.EnqueueDownload(m, m.GetDefaultVariant(_svc.Settings.DefaultArchitecture), _svc.Settings.DefaultLanguage);
                queued++;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Download Blocked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }
        MessageBox.Show(this, $"Queued {queued} package(s) in Downloads.", "Batch Download Started", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void QueueSelectedPackages()
    {
        if (_checkedIds.Count == 0) return;
        int added = 0;
        var skipped = new List<string>();
        foreach (var id in _checkedIds)
        {
            var m = _svc.Catalog.GetById(id);
            if (m == null) continue;
            if (!_downloadedByPkg.TryGetValue(id, out var copies) || copies.Count == 0)
            {
                skipped.Add($"{m.Name}: Not downloaded offline");
                continue;
            }
            var (ok, reason) = _svc.InstallQueue.Enqueue(m, copies[0]);
            if (ok) added++; else skipped.Add(reason);
        }

        var msg = $"Added {added} package(s) to the Sequential Installation Queue.";
        if (skipped.Count > 0) msg += "\n\nSkipped:\n- " + string.Join("\n- ", skipped.Take(8));
        MessageBox.Show(this, msg, "Installation Queue", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void AddCurrentToQueue()
    {
        if (_selectedManifest == null) return;
        var copy = GetSelectedDownloadedCopy(_selectedManifest);
        if (copy == null) return;
        var (ok, reason) = _svc.InstallQueue.Enqueue(_selectedManifest, copy);
        MessageBox.Show(this, reason, "Installation Queue", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    private async Task RunPrimaryActionAsync()
    {
        if (_selectedManifest == null) return;
        var copy = GetSelectedDownloadedCopy(_selectedManifest);
        if (copy == null) return;

        if (_svc.Settings.WarnOnCommercialLicenseRestrictions && _selectedManifest.License.RequiresCommercialWarning)
        {
            var licConfirm = MessageBox.Show(this,
                $"COMMERCIAL LICENSING NOTICE for {_selectedManifest.Name}:\n\n" +
                $"Classification: {PackageMetadataHelpers.LicenseBadgeText(_selectedManifest.License.Classification)}\n" +
                $"{_selectedManifest.License.Notes}\n\n" +
                "Verify you have appropriate authorization/licensing before proceeding. Continue?",
                "License Compliance Notice", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (licConfirm != DialogResult.Yes) return;
        }

        bool confirmed = true;
        if (_selectedManifest.RequiresSafetyConfirmation)
        {
            var warn = MessageBox.Show(this,
                string.IsNullOrWhiteSpace(_selectedManifest.SafetyWarningMessage)
                    ? $"Confirm launching {_selectedManifest.Name}?"
                    : _selectedManifest.SafetyWarningMessage,
                $"Safety Confirmation — {_selectedManifest.Name}",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            confirmed = warn == DialogResult.Yes;
            if (!confirmed) return;
        }

        _btnPrimaryAction.Enabled = false;
        try
        {
            var result = await _svc.Executor.ExecuteAsync(
                _selectedManifest,
                copy,
                silent: false,
                createRestorePointForDrivers: _svc.Settings.CreateRestorePointBeforeDriverInstall,
                safetyConfirmed: confirmed);

            MessageBox.Show(this, $"{result.Status}\n\n{result.Message}", _selectedManifest.Name, MessageBoxButtons.OK,
                result.Status == InstallStatus.Failed ? MessageBoxIcon.Error : MessageBoxIcon.Information);
        }
        finally
        {
            _btnPrimaryAction.Enabled = true;
        }
    }

    private async Task ImportLocalForCurrentAsync()
    {
        if (_selectedManifest == null) return;
        using var ofd = new OpenFileDialog
        {
            Title = $"Import Official Local Package for {_selectedManifest.Name}",
            Filter = "Installers, Archives, ISOs, APKs|*.exe;*.msi;*.msix;*.msixbundle;*.zip;*.iso;*.apk;*.7z|All Files|*.*"
        };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;

        var variant = GetSelectedVariant(_selectedManifest);
        try
        {
            var rec = await _svc.Downloads.ImportLocalPackageAsync(_selectedManifest, variant, ofd.FileName, _selectedManifest.Version);
            RefreshView();
            MessageBox.Show(this,
                $"Imported {rec.FileName} ({PackageMetadataHelpers.FormatBytes(rec.FileSizeBytes)}).\nSHA-256: {rec.Sha256}\nSignature: {rec.SignatureStatus} ({rec.SignerSubject ?? "N/A"})",
                "Local Package Imported", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Import Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task CheckLatestOnlineAsync()
    {
        if (_selectedManifest == null) return;
        _btnCheckUpdate.Enabled = false;
        try
        {
            var res = await _svc.Downloads.CheckLatestReleaseOnlineAsync(
                _selectedManifest, GetSelectedVariant(_selectedManifest), _svc.Settings.DefaultLanguage);
            PopulateInspector(_selectedManifest);
            MessageBox.Show(this,
                $"Latest Official Release: {res.Version}\nAuto-Downloadable: {(res.CanAutoDownload ? "Yes" : "Manual/Import")}\n" +
                $"{(res.FileName != "" ? $"Asset: {res.FileName}\n" : "")}" +
                $"{res.GuidanceMessage ?? ""}",
                $"Online Check — {_selectedManifest.Name}", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Online Check Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _btnCheckUpdate.Enabled = _svc.Settings.Mode == OperatingMode.PrepareAndDownload;
        }
    }

    private async Task MountCurrentIsoAsync()
    {
        if (_selectedManifest == null) return;
        var copy = GetSelectedDownloadedCopy(_selectedManifest);
        if (copy == null) return;
        var full = _svc.Storage.ResolveRelativePath(copy.RelativePath);
        var (ok, msg) = await _svc.Executor.MountIsoReadOnlyAsync(full);
        MessageBox.Show(this, msg, "Mount ISO", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    private void OpenOfficialUrl()
    {
        if (_selectedManifest == null || string.IsNullOrWhiteSpace(_selectedManifest.Source.OfficialPageUrl)) return;
        try { Process.Start(new ProcessStartInfo { FileName = _selectedManifest.Source.OfficialPageUrl, UseShellExecute = true }); } catch { }
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        _detailPanel.BackColor = palette.SurfaceBg;
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}
