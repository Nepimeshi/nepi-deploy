using NepiDeploy.App.Theme;
using NepiDeploy.Catalog;
using NepiDeploy.Core;
using NepiDeploy.Core.Models;
using NepiDeploy.Core.Security;
using NepiDeploy.Install;
using NepiDeploy.Reporting;

namespace NepiDeploy.App.Dialogs;

public enum SameCategoryDecision
{
    Cancel,
    KeepBoth,
    ReplacePrevious
}

public enum MissingPackagesDecision
{
    Cancel,
    DownloadMissing,
    DeselectAndContinue
}

public sealed class MissingPackagesDialog : Form
{
    public MissingPackagesDecision Decision { get; private set; } = MissingPackagesDecision.Cancel;

    public MissingPackagesDialog(List<PackageManifest> missing, bool hasReadyApps, ThemePalette palette)
    {
        Text = "Selected Applications Need Downloading First";
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(NativeUiHelpers.S(this, 760), NativeUiHelpers.S(this, 460));
        MinimumSize = new Size(NativeUiHelpers.S(this, 640), NativeUiHelpers.S(this, 380));
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        Font = new Font("Segoe UI", 9.2f);
        NativeUiHelpers.ApplyDarkTitleBar(this, palette.IsDark);

        int pad = NativeUiHelpers.S(this, 20);
        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(pad) };

        // Bottom: Action buttons (Dock.Bottom guarantees buttons are ALWAYS visible!)
        var btns = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = NativeUiHelpers.S(this, 50),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, NativeUiHelpers.S(this, 10), 0, 0)
        };
        var btnCancel = NativeUiHelpers.CreateStyledButton("Cancel", palette, height: NativeUiHelpers.S(this, 36));
        btnCancel.Margin = new Padding(NativeUiHelpers.S(this, 8), 0, 0, 0);
        btnCancel.Click += (_, _) => { Decision = MissingPackagesDecision.Cancel; Close(); };

        var btnDownload = NativeUiHelpers.CreateStyledButton("Download Missing Now", palette, primary: true, height: NativeUiHelpers.S(this, 36));
        btnDownload.Margin = new Padding(NativeUiHelpers.S(this, 8), 0, 0, 0);
        btnDownload.Click += (_, _) => { Decision = MissingPackagesDecision.DownloadMissing; Close(); };

        var btnDeselect = NativeUiHelpers.CreateStyledButton("Deselect Missing & Continue", palette, height: NativeUiHelpers.S(this, 36));
        btnDeselect.Enabled = hasReadyApps;
        btnDeselect.Click += (_, _) => { Decision = MissingPackagesDecision.DeselectAndContinue; Close(); };
        btns.Controls.AddRange(new Control[] { btnCancel, btnDownload, btnDeselect });

        // Top: Title + explanation
        var top = new Panel { Dock = DockStyle.Top, Height = NativeUiHelpers.S(this, 90) };
        var lblTitle = new Label
        {
            Text = "Cannot install undownloaded or unverified applications",
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = NativeUiHelpers.S(this, 32),
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = palette.Warning
        };
        var lblDesc = new Label
        {
            Text = "Nepi Deploy never silently downloads missing files during installation. Download the packages below first or deselect them to install only your ready apps:",
            UseMnemonic = false,
            Dock = DockStyle.Fill,
            ForeColor = palette.TextSecondary,
            Padding = new Padding(0, NativeUiHelpers.S(this, 4), 0, NativeUiHelpers.S(this, 8))
        };
        top.Controls.Add(lblDesc);
        top.Controls.Add(lblTitle);

        // Center: Grid
        var grid = NativeUiHelpers.CreateModernGrid(palette);
        grid.ColumnHeadersHeight = NativeUiHelpers.S(this, 36);
        grid.RowTemplate.Height = NativeUiHelpers.S(this, 36);
        grid.Columns.Add("app", "Application");
        grid.Columns.Add("cat", "Category");
        grid.Columns.Add("src", "How to Obtain");
        grid.Columns["app"]!.FillWeight = 34;
        grid.Columns["cat"]!.FillWeight = 24;
        grid.Columns["src"]!.FillWeight = 42;
        foreach (var m in missing)
        {
            bool manual = m.Source.Adapter is "OfficialWebManual" or "NvidiaDriver" or "AmdDriver" or "IntelDriver" || m.Source.ImportOnly;
            int idx = grid.Rows.Add(m.Name, PackageMetadataHelpers.CategoryDisplayName(m.Category),
                manual ? "Download from Official Site & Import Local" : "Download via Nepi Deploy");
            grid.Rows[idx].Height = NativeUiHelpers.S(this, 36);
        }

        host.Controls.Add(grid);
        host.Controls.Add(top);
        host.Controls.Add(btns);
        Controls.Add(host);

        AcceptButton = btnDownload;
        CancelButton = btnCancel;
    }
}

public sealed class PreInstallSummaryDialog : Form
{
    public bool Confirmed { get; private set; }
    public bool SilentMode => _chkSilent.Checked;
    private readonly CheckBox _chkSilent = new();

    public PreInstallSummaryDialog(
        List<(PackageManifest Manifest, DownloadedPackageRecord Record)> readyItems,
        List<(PackageManifest Manifest, string Reason)> excludedItems,
        ThemePalette palette)
    {
        Text = "Pre-Installation Summary — Install on Device";
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(NativeUiHelpers.S(this, 860), NativeUiHelpers.S(this, 560));
        MinimumSize = new Size(NativeUiHelpers.S(this, 700), NativeUiHelpers.S(this, 440));
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        Font = new Font("Segoe UI", 9.2f);
        NativeUiHelpers.ApplyDarkTitleBar(this, palette.IsDark);

        int pad = NativeUiHelpers.S(this, 20);
        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(pad) };

        // 1. BOTTOM: Warnings + Silent checkbox + Confirm & Cancel buttons (PINNED to bottom so NEVER cut off!)
        var overlaps = CategoryOverlapDetector.FindAllCategoryOverlaps(readyItems.Select(x => x.Manifest));
        var bottomWrap = new Panel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, NativeUiHelpers.S(this, 10), 0, 0) };

        var btnBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = NativeUiHelpers.S(this, 46),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, NativeUiHelpers.S(this, 6), 0, 0)
        };
        var btnCancel = NativeUiHelpers.CreateStyledButton("Cancel", palette, height: NativeUiHelpers.S(this, 36));
        btnCancel.Margin = new Padding(NativeUiHelpers.S(this, 10), 0, 0, 0);
        btnCancel.Click += (_, _) => { Confirmed = false; Close(); };

        var btnConfirm = NativeUiHelpers.CreateStyledButton($"Confirm & Install ({readyItems.Count})", palette, primary: true, height: NativeUiHelpers.S(this, 36));
        btnConfirm.Enabled = readyItems.Count > 0;
        btnConfirm.Click += (_, _) => { Confirmed = true; Close(); };
        btnBar.Controls.AddRange(new Control[] { btnCancel, btnConfirm });

        _chkSilent.Text = "Use validated silent installation arguments where supported (uncheck to choose custom drive/folder)";
        _chkSilent.UseMnemonic = false;
        _chkSilent.Checked = true;
        _chkSilent.Dock = DockStyle.Bottom;
        _chkSilent.Height = NativeUiHelpers.S(this, 28);
        _chkSilent.ForeColor = palette.TextPrimary;

        bottomWrap.Controls.Add(btnBar);
        bottomWrap.Controls.Add(_chkSilent);

        if (excludedItems.Count > 0)
        {
            string exclTxt = $"Excluded from automatic install ({excludedItems.Count}): " +
                string.Join("; ", excludedItems.Select(x => $"{x.Manifest.Name} ({x.Reason})"));
            var lblExcl = new Label
            {
                Text = exclTxt,
                UseMnemonic = false,
                Dock = DockStyle.Bottom,
                Height = NativeUiHelpers.MeasureWrappedHeight(exclTxt, Font, NativeUiHelpers.S(this, 800), NativeUiHelpers.S(this, 8)),
                ForeColor = palette.TextSecondary
            };
            bottomWrap.Controls.Add(lblExcl);
        }

        if (overlaps.Count > 0)
        {
            string overlapTxt = "SAME-CATEGORY WARNING: " + string.Join(" | ",
                overlaps.Select(o => $"{o.CategoryName} ({string.Join(", ", o.Packages.Select(p => p.Name))}) — {o.GuidanceNote}"));
            var lblOverlap = new Label
            {
                Text = overlapTxt,
                UseMnemonic = false,
                Dock = DockStyle.Bottom,
                Height = NativeUiHelpers.MeasureWrappedHeight(overlapTxt, new Font("Segoe UI", 8.8f, FontStyle.Bold), NativeUiHelpers.S(this, 800), NativeUiHelpers.S(this, 10)),
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                ForeColor = palette.Danger
            };
            bottomWrap.Controls.Add(lblOverlap);
        }

        // 2. TOP: Title + Admin Status Note
        bool isAdmin = FileVerificationService.IsRunningAsAdministrator();
        var topWrap = new Panel { Dock = DockStyle.Top, Height = NativeUiHelpers.S(this, 84) };
        var lblTitle = new Label
        {
            Text = $"Ready to Install {readyItems.Count} Verified Application(s) Sequentially",
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = NativeUiHelpers.S(this, 34),
            Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
            ForeColor = palette.TextPrimary
        };
        var lblAdmin = new Label
        {
            Text = isAdmin
                ? "Administrator privileges detected. Applications will install onto this PC from your local portable library with independent verification."
                : "WARNING: Running as Standard User. Most Windows installers require Administrator privileges — restart as Administrator if installs fail.",
            UseMnemonic = false,
            Dock = DockStyle.Fill,
            ForeColor = isAdmin ? palette.Mint : palette.Warning,
            Padding = new Padding(0, NativeUiHelpers.S(this, 2), 0, NativeUiHelpers.S(this, 8))
        };
        topWrap.Controls.Add(lblAdmin);
        topWrap.Controls.Add(lblTitle);

        // 3. CENTER: Modern Dark DataGridView
        var grid = NativeUiHelpers.CreateModernGrid(palette);
        grid.ColumnHeadersHeight = NativeUiHelpers.S(this, 36);
        grid.RowTemplate.Height = NativeUiHelpers.S(this, 36);
        grid.Columns.Add("app", "Application");
        grid.Columns.Add("ver", "Version");
        grid.Columns.Add("type", "Type");
        grid.Columns.Add("sig", "Signature");
        grid.Columns.Add("notes", "License / Notes");
        grid.Columns["app"]!.FillWeight = 25;
        grid.Columns["ver"]!.FillWeight = 13;
        grid.Columns["type"]!.FillWeight = 14;
        grid.Columns["sig"]!.FillWeight = 16;
        grid.Columns["notes"]!.FillWeight = 32;

        foreach (var (m, r) in readyItems)
        {
            var note = new List<string>();
            if (m.License.RequiresCommercialWarning) note.Add(PackageMetadataHelpers.LicenseBadgeText(m.License.Classification));
            if (m.RequiresOnlineActivation) note.Add("Activation required later");
            if (m.InstallCommand.MayRequireReboot) note.Add("May require reboot");
            if (note.Count == 0) note.Add("Offline ready");
            int idx = grid.Rows.Add(m.Name, r.Version, m.PackageType.ToString(), r.SignatureStatus.ToString(), string.Join(" • ", note));
            grid.Rows[idx].Height = NativeUiHelpers.S(this, 36);
        }

        // Dock order: Fill first, then Top & Bottom
        host.Controls.Add(grid);
        host.Controls.Add(topWrap);
        host.Controls.Add(bottomWrap);
        Controls.Add(host);

        AcceptButton = btnConfirm;
        CancelButton = btnCancel;
    }
}

public sealed class FinalInstallReportDialog : Form
{
    public FinalInstallReportDialog(List<InstallHistoryEntry> sessionResults, ReportingAndHistoryService reporting, ThemePalette palette)
    {
        Text = "Final Installation Report — Nepi Deploy";
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(NativeUiHelpers.S(this, 840), NativeUiHelpers.S(this, 520));
        MinimumSize = new Size(NativeUiHelpers.S(this, 680), NativeUiHelpers.S(this, 420));
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        Font = new Font("Segoe UI", 9.2f);
        NativeUiHelpers.ApplyDarkTitleBar(this, palette.IsDark);

        int okCount = sessionResults.Count(r => r.Status is InstallStatus.InstalledAndVerified or InstallStatus.AlreadyInstalled or InstallStatus.RebootRequired or InstallStatus.ActivationRequired);
        int failCount = sessionResults.Count(r => r.Status == InstallStatus.Failed);

        int pad = NativeUiHelpers.S(this, 20);
        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(pad) };

        var btns = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = NativeUiHelpers.S(this, 50),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, NativeUiHelpers.S(this, 10), 0, 0)
        };
        var btnClose = NativeUiHelpers.CreateStyledButton("Close", palette, primary: true, height: NativeUiHelpers.S(this, 36));
        btnClose.Margin = new Padding(NativeUiHelpers.S(this, 8), 0, 0, 0);
        btnClose.Click += (_, _) => Close();
        var btnHtml = NativeUiHelpers.CreateStyledButton("Export HTML", palette, height: NativeUiHelpers.S(this, 36));
        btnHtml.Margin = new Padding(NativeUiHelpers.S(this, 8), 0, 0, 0);
        btnHtml.Click += (_, _) => { var p = reporting.ExportInstallationReportHtml(sessionResults); MessageBox.Show(this, $"Saved:\n{p}", "Report Exported"); };
        var btnTxt = NativeUiHelpers.CreateStyledButton("Export TXT", palette, height: NativeUiHelpers.S(this, 36));
        btnTxt.Margin = new Padding(NativeUiHelpers.S(this, 8), 0, 0, 0);
        btnTxt.Click += (_, _) => { var p = reporting.ExportInstallationReportTxt(sessionResults); MessageBox.Show(this, $"Saved:\n{p}", "Report Exported"); };
        var btnCsv = NativeUiHelpers.CreateStyledButton("Export CSV", palette, height: NativeUiHelpers.S(this, 36));
        btnCsv.Click += (_, _) => { var p = reporting.ExportInstallationReportCsv(sessionResults); MessageBox.Show(this, $"Saved:\n{p}", "Report Exported"); };
        btns.Controls.AddRange(new Control[] { btnClose, btnHtml, btnTxt, btnCsv });

        var lblHdr = new Label
        {
            Text = $"Installation Complete — {okCount} Succeeded / Verified, {failCount} Failed ({sessionResults.Count} total)",
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = NativeUiHelpers.S(this, 40),
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = failCount > 0 ? palette.Warning : palette.Mint
        };

        var grid = NativeUiHelpers.CreateModernGrid(palette);
        grid.ColumnHeadersHeight = NativeUiHelpers.S(this, 36);
        grid.RowTemplate.Height = NativeUiHelpers.S(this, 36);
        grid.Columns.Add("app", "Application");
        grid.Columns.Add("ver", "Version");
        grid.Columns.Add("status", "Verified Status");
        grid.Columns.Add("res", "Details & Evidence");
        grid.Columns["app"]!.FillWeight = 24;
        grid.Columns["ver"]!.FillWeight = 12;
        grid.Columns["status"]!.FillWeight = 18;
        grid.Columns["res"]!.FillWeight = 46;

        foreach (var e in sessionResults)
        {
            int idx = grid.Rows.Add(e.PackageName, e.Version, e.Status.ToString(), e.ResultMessage);
            grid.Rows[idx].Height = NativeUiHelpers.S(this, 36);
            grid.Rows[idx].Cells["status"].Style.ForeColor = e.Status switch
            {
                InstallStatus.InstalledAndVerified or InstallStatus.AlreadyInstalled => palette.Mint,
                InstallStatus.Failed => palette.Danger,
                _ => palette.Warning
            };
        }

        host.Controls.Add(grid);
        host.Controls.Add(lblHdr);
        host.Controls.Add(btns);
        Controls.Add(host);

        AcceptButton = btnClose;
        CancelButton = btnClose;
    }
}
