using System.Diagnostics;
using NepiDeploy.App.Theme;
using NepiDeploy.Core;
using NepiDeploy.Core.Models;

namespace NepiDeploy.App.Dialogs;

/// <summary>
/// Clean, modern Package Details & Actions modal opened when clicking an application's Details button
/// or double-clicking a row in the Unified Software Library.
/// </summary>
public sealed class PackageDetailsDialog : Form
{
    private readonly AppServices _svc;
    private readonly PackageManifest _manifest;
    private readonly ThemePalette _palette;

    private readonly ComboBox _cmbVariant = new();
    private readonly ComboBox _cmbEdition = new();
    private readonly ComboBox _cmbStoredCopy = new();
    private readonly Label _lblDlStatus = new();
    private readonly Label _lblInstStatus = new();
    private readonly Label _lblLicense = new();
    private readonly Button _btnDownload;
    private readonly Button _btnDeviceAction;
    private readonly Button _btnMountIso;
    private readonly RichTextBox _rtbInfo = new();

    private List<DownloadedPackageRecord> _copies = new();

    public PackageDetailsDialog(AppServices svc, PackageManifest manifest, ThemePalette palette)
    {
        _svc = svc;
        _manifest = manifest;
        _palette = palette;

        Text = $"{manifest.Name} — Package Details & Actions";
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(NativeUiHelpers.S(this, 800), NativeUiHelpers.S(this, 600));
        MinimumSize = new Size(NativeUiHelpers.S(this, 660), NativeUiHelpers.S(this, 480));
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        Font = new Font("Segoe UI", 9.2f);
        NativeUiHelpers.ApplyDarkTitleBar(this, palette.IsDark);

        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(NativeUiHelpers.S(this, 20)) };

        // Pinned Bottom Close Bar
        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = NativeUiHelpers.S(this, 48),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, NativeUiHelpers.S(this, 10), 0, 0)
        };
        var btnClose = NativeUiHelpers.CreateStyledButton("Close", palette, primary: true, height: NativeUiHelpers.S(this, 34));
        btnClose.Click += (_, _) => Close();
        footer.Controls.Add(btnClose);

        // Top stacked header + badges + pickers + action buttons
        var topStack = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 4 };
        topStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var hdr = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        hdr.Controls.Add(NativeUiHelpers.CreateLabel(manifest.Name, 13.5f, FontStyle.Bold));
        var sub = NativeUiHelpers.CreateLabel($"{manifest.Publisher}  •  {PackageMetadataHelpers.CategoryDisplayName(manifest.Category)}  •  {manifest.PackageType}", 9f);
        sub.Tag = "secondary";
        hdr.Controls.Add(sub);
        topStack.Controls.Add(hdr, 0, 0);

        var badges = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(0, 8, 0, 10) };
        _lblDlStatus.UseMnemonic = false; _lblDlStatus.AutoSize = true; _lblDlStatus.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        _lblInstStatus.UseMnemonic = false; _lblInstStatus.AutoSize = true; _lblInstStatus.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        _lblLicense.UseMnemonic = false; _lblLicense.AutoSize = true; _lblLicense.Font = new Font("Segoe UI", 8.8f);
        badges.Controls.AddRange(new Control[] { _lblDlStatus, _lblInstStatus, _lblLicense });
        topStack.Controls.Add(badges, 0, 1);

        var pickers = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = 3, Padding = new Padding(0, 0, 0, 10) };
        pickers.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, NativeUiHelpers.S(this, 125)));
        pickers.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _cmbVariant.DropDownStyle = ComboBoxStyle.DropDownList; _cmbVariant.Dock = DockStyle.Fill;
        _cmbEdition.DropDownStyle = ComboBoxStyle.DropDownList; _cmbEdition.Dock = DockStyle.Fill;
        _cmbStoredCopy.DropDownStyle = ComboBoxStyle.DropDownList; _cmbStoredCopy.Dock = DockStyle.Fill;
        pickers.Controls.Add(NativeUiHelpers.CreateLabel("Variant / Arch:", 9f), 0, 0); pickers.Controls.Add(_cmbVariant, 1, 0);
        pickers.Controls.Add(NativeUiHelpers.CreateLabel("Edition:", 9f), 0, 1); pickers.Controls.Add(_cmbEdition, 1, 1);
        pickers.Controls.Add(NativeUiHelpers.CreateLabel("USB Package:", 9f), 0, 2); pickers.Controls.Add(_cmbStoredCopy, 1, 2);
        topStack.Controls.Add(pickers, 0, 2);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(0, 2, 0, 10) };
        int bh = NativeUiHelpers.S(this, 34);
        _btnDownload = NativeUiHelpers.CreateStyledButton("Download Package", palette, primary: true, height: bh);
        _btnDownload.Click += (_, _) => DownloadOrResume();

        _btnDeviceAction = NativeUiHelpers.CreateStyledButton(PackageMetadataHelpers.ActionButtonLabel(manifest.PackageType), palette, height: bh);
        _btnDeviceAction.Click += async (_, _) => await RunDeviceActionAsync();

        var btnImport = NativeUiHelpers.CreateStyledButton("Import Local File", palette, height: bh);
        btnImport.Click += async (_, _) => await ImportLocalAsync();

        var btnCheck = NativeUiHelpers.CreateStyledButton("Check Update", palette, height: bh);
        btnCheck.Click += async (_, _) => await CheckUpdateAsync(btnCheck);

        _btnMountIso = NativeUiHelpers.CreateStyledButton("Mount ISO", palette, height: bh);
        _btnMountIso.Click += async (_, _) => await MountIsoAsync();

        var btnSite = NativeUiHelpers.CreateStyledButton("Official Website", palette, height: bh);
        btnSite.Click += (_, _) => OpenOfficialUrl();

        actions.Controls.AddRange(new Control[] { _btnDownload, _btnDeviceAction, btnImport, btnCheck, _btnMountIso, btnSite });
        topStack.Controls.Add(actions, 0, 3);

        _rtbInfo.Dock = DockStyle.Fill;
        _rtbInfo.ReadOnly = true;
        _rtbInfo.BorderStyle = BorderStyle.FixedSingle;
        _rtbInfo.Font = new Font("Segoe UI", 9.1f);

        host.Controls.Add(_rtbInfo);
        host.Controls.Add(topStack);
        host.Controls.Add(footer);
        Controls.Add(host);
        AcceptButton = btnClose;
        CancelButton = btnClose;
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
        RefreshDetails();
    }

    private void RefreshDetails()
    {
        _copies = _svc.Storage.LoadDownloadedLibrary()
            .Where(r => r.PackageId.Equals(_manifest.Id, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.DownloadedAtUtc)
            .ToList();

        var dl = _svc.GetDownloadBadge(_manifest.Id, _copies, out var pct);
        var inst = _svc.GetInstallBadge(_manifest.Id);
        bool hasLocal = _copies.Count > 0;
        bool manualSource = _manifest.Source.Adapter is "OfficialWebManual" or "NvidiaDriver" or "AmdDriver" or "IntelDriver" || _manifest.Source.ImportOnly;

        _lblDlStatus.Text = $"Download Status: {UnifiedStatusText.FormatDownload(dl, pct)}";
        _lblDlStatus.ForeColor = dl switch
        {
            UnifiedDownloadBadge.Downloaded => _palette.Mint,
            UnifiedDownloadBadge.Downloading => _palette.Accent,
            UnifiedDownloadBadge.VerificationFailed => _palette.Danger,
            _ => _palette.Warning
        };

        _lblInstStatus.Text = $"Install Status: {UnifiedStatusText.FormatInstall(inst)}";
        _lblInstStatus.ForeColor = inst switch
        {
            UnifiedInstallBadge.Installed or UnifiedInstallBadge.AlreadyInstalled => _palette.Mint,
            UnifiedInstallBadge.Failed => _palette.Danger,
            UnifiedInstallBadge.RebootRequired or UnifiedInstallBadge.ActivationRequired => _palette.Warning,
            _ => _palette.TextSecondary
        };

        _lblLicense.Text = $"License: {PackageMetadataHelpers.LicenseBadgeText(_manifest.License.Classification)} ({_manifest.License.LicenseType})";
        _lblLicense.ForeColor = _manifest.License.RequiresCommercialWarning ? _palette.Warning : _palette.TextSecondary;

        _btnDownload.Text = dl == UnifiedDownloadBadge.Paused ? "Resume Download"
            : dl == UnifiedDownloadBadge.UpdateAvailable ? "Download Update"
            : manualSource ? "Vendor Download Info" : (hasLocal ? "Re-download" : "Download Package");

        _btnDeviceAction.Enabled = hasLocal;
        _btnMountIso.Visible = _manifest.PackageType == PackageType.BootableIso && hasLocal;

        _cmbVariant.Items.Clear();
        foreach (var v in _manifest.Variants) _cmbVariant.Items.Add(v.DisplayLabel);
        if (_cmbVariant.Items.Count > 0) _cmbVariant.SelectedIndex = 0;

        _cmbEdition.Items.Clear();
        if (_manifest.AvailableEditions.Count > 0)
        {
            foreach (var ed in _manifest.AvailableEditions) _cmbEdition.Items.Add(ed);
            _cmbEdition.SelectedIndex = 0;
            _cmbEdition.Enabled = true;
        }
        else { _cmbEdition.Items.Add("Standard"); _cmbEdition.SelectedIndex = 0; _cmbEdition.Enabled = false; }

        _cmbStoredCopy.Items.Clear();
        if (hasLocal)
        {
            foreach (var c in _copies)
                _cmbStoredCopy.Items.Add($"v{c.Version} [{c.Architecture}] ({PackageMetadataHelpers.FormatBytes(c.FileSizeBytes)})");
            _cmbStoredCopy.SelectedIndex = 0;
        }
        else { _cmbStoredCopy.Items.Add("Not stored locally"); _cmbStoredCopy.SelectedIndex = 0; }

        var lines = new List<string>
        {
            _manifest.Description,
            "",
            $"Minimum Windows: {_manifest.MinimumWindowsVersion}",
            $"Activation: {_manifest.ActivationRequirements}"
        };
        if (!string.IsNullOrWhiteSpace(_manifest.OfflineLimitationsNote)) lines.Add($"Offline Note: {_manifest.OfflineLimitationsNote}");
        if (!string.IsNullOrWhiteSpace(_manifest.License.Notes)) lines.Add($"License Notes: {_manifest.License.Notes}");
        if (!string.IsNullOrWhiteSpace(_manifest.Source.ImportGuidance)) lines.Add($"How to Obtain: {_manifest.Source.ImportGuidance}");
        if (_manifest.IsUnsupportedLegacy) lines.Add("SECURITY WARNING: Unsupported End-of-Support release — no vendor security updates.");

        if (!string.IsNullOrWhiteSpace(_manifest.CompanionPackageId))
        {
            var compCopies = _svc.Storage.LoadDownloadedLibrary()
                .Where(r => r.PackageId.Equals(_manifest.CompanionPackageId, StringComparison.OrdinalIgnoreCase)).ToList();
            lines.Add("");
            lines.Add($"Companion Package ({_manifest.CompanionPackageId}): {(compCopies.Count > 0 ? $"Stored v{compCopies[0].Version}" : "Not downloaded")}");
            if (hasLocal && compCopies.Count > 0 && !string.Equals(_copies[0].Version, compCopies[0].Version, StringComparison.OrdinalIgnoreCase))
                lines.Add("VERSION WARNING: Windows client and Android APK versions differ — update both together.");
        }

        if (hasLocal)
        {
            var c = _copies[0];
            lines.Add("");
            lines.Add($"Portable Path: {c.RelativePath}");
            lines.Add($"SHA-256: {c.Sha256 ?? "N/A"} {(c.Sha256MatchedAuthoritative ? "(VERIFIED)" : "")}");
            lines.Add($"Signature: {c.SignatureStatus} ({c.SignerSubject ?? "N/A"})");
        }
        if (!string.IsNullOrWhiteSpace(_manifest.SetupInstructions)) { lines.Add(""); lines.Add(_manifest.SetupInstructions); }
        if (!string.IsNullOrWhiteSpace(_manifest.Changelog)) { lines.Add(""); lines.Add("--- Changelog ---"); lines.Add(_manifest.Changelog); }
        _rtbInfo.Text = string.Join(Environment.NewLine, lines);
    }

    private PackageVariant SelectedVariant =>
        _manifest.Variants.Count == 0 ? _manifest.GetDefaultVariant(_svc.Settings.DefaultArchitecture) : _manifest.Variants[Math.Clamp(_cmbVariant.SelectedIndex, 0, _manifest.Variants.Count - 1)];

    private void DownloadOrResume()
    {
        var active = _svc.Downloads.GetQueueSnapshot().LastOrDefault(d => d.PackageId.Equals(_manifest.Id, StringComparison.OrdinalIgnoreCase));
        if (active?.Status == DownloadStatus.Paused)
        {
            _svc.Downloads.ResumeDownload(active.TaskId);
            RefreshDetails();
            return;
        }

        bool manual = _manifest.Source.Adapter is "OfficialWebManual" or "NvidiaDriver" or "AmdDriver" or "IntelDriver" || _manifest.Source.ImportOnly;
        if (manual)
        {
            if (MessageBox.Show(this, $"{_manifest.Source.ImportGuidance}\n\nOpen {_manifest.Source.OfficialPageUrl} in your browser?", _manifest.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                OpenOfficialUrl();
            return;
        }

        try
        {
            var ed = _cmbEdition.Enabled ? _cmbEdition.SelectedItem?.ToString() : null;
            _svc.Downloads.EnqueueDownload(_manifest, SelectedVariant, _svc.Settings.DefaultLanguage, ed);
            MessageBox.Show(this, $"Queued {_manifest.Name} for download.", "Download Started", MessageBoxButtons.OK, MessageBoxIcon.Information);
            RefreshDetails();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Download Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private async Task RunDeviceActionAsync()
    {
        if (_copies.Count == 0) return;
        var copy = _copies[Math.Clamp(_cmbStoredCopy.SelectedIndex, 0, _copies.Count - 1)];

        if (_svc.Settings.WarnOnCommercialLicenseRestrictions && _manifest.License.RequiresCommercialWarning)
        {
            if (MessageBox.Show(this, $"COMMERCIAL LICENSE NOTICE — {_manifest.Name}\n\n{PackageMetadataHelpers.LicenseBadgeText(_manifest.License.Classification)}\n{_manifest.License.Notes}\n\nContinue?", "License Notice", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
        }

        bool confirmed = true;
        if (_manifest.RequiresSafetyConfirmation)
        {
            confirmed = MessageBox.Show(this, string.IsNullOrWhiteSpace(_manifest.SafetyWarningMessage) ? $"Confirm launching {_manifest.Name}?" : _manifest.SafetyWarningMessage, $"Safety Confirmation — {_manifest.Name}", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
            if (!confirmed) return;
        }

        _btnDeviceAction.Enabled = false;
        try
        {
            var res = await _svc.Executor.ExecuteAsync(_manifest, copy, silent: false, createRestorePointForDrivers: _svc.Settings.CreateRestorePointBeforeDriverInstall, safetyConfirmed: confirmed);
            _svc.LibraryState.LastRecordedInstallStatuses[_manifest.Id] = res.Status;
            _svc.LibraryState.LastRecordedInstallMessages[_manifest.Id] = res.Message;
            _svc.SaveLibraryState();
            await _svc.RefreshInstalledStatusScanAsync();
            MessageBox.Show(this, $"{res.Status}\n\n{res.Message}", _manifest.Name, MessageBoxButtons.OK, res.Status == InstallStatus.Failed ? MessageBoxIcon.Error : MessageBoxIcon.Information);
        }
        finally
        {
            RefreshDetails();
        }
    }

    private async Task ImportLocalAsync()
    {
        using var ofd = new OpenFileDialog { Title = $"Import Official Local File for {_manifest.Name}", Filter = "All Supported|*.exe;*.msi;*.msix;*.msixbundle;*.zip;*.iso;*.apk;*.7z|All Files|*.*" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var rec = await _svc.Downloads.ImportLocalPackageAsync(_manifest, SelectedVariant, ofd.FileName, _manifest.Version);
            _svc.LibraryState.FailedDownloadReasons.Remove(_manifest.Id);
            _svc.LibraryState.VerificationFailedPackages.Remove(_manifest.Id);
            _svc.SaveLibraryState();
            RefreshDetails();
            MessageBox.Show(this, $"Imported {rec.FileName}\nSHA-256: {rec.Sha256}\nSignature: {rec.SignatureStatus}", "Imported", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Import Failed", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task CheckUpdateAsync(Button btn)
    {
        btn.Enabled = false;
        try
        {
            var res = await _svc.Downloads.CheckLatestReleaseOnlineAsync(_manifest, SelectedVariant, _svc.Settings.DefaultLanguage);
            if (!string.IsNullOrWhiteSpace(res.Version))
            {
                _svc.LibraryState.DiscoveredOnlineVersions[_manifest.Id] = res.Version;
                _svc.SaveLibraryState();
            }
            RefreshDetails();
            MessageBox.Show(this, $"Latest Release: {res.Version}\nAuto-Downloadable: {(res.CanAutoDownload ? "Yes" : "Manual / Import")}\n{res.GuidanceMessage ?? ""}", "Update Check", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Update Check Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        finally { btn.Enabled = true; }
    }

    private async Task MountIsoAsync()
    {
        if (_copies.Count == 0) return;
        var (ok, msg) = await _svc.Executor.MountIsoReadOnlyAsync(_svc.Storage.ResolveRelativePath(_copies[0].RelativePath));
        MessageBox.Show(this, msg, "Mount ISO", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    private void OpenOfficialUrl()
    {
        if (string.IsNullOrWhiteSpace(_manifest.Source.OfficialPageUrl)) return;
        try { Process.Start(new ProcessStartInfo { FileName = _manifest.Source.OfficialPageUrl, UseShellExecute = true }); } catch { }
    }
}
