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

public sealed class SameCategoryWarningDialog : Form
{
    public SameCategoryDecision Decision { get; private set; } = SameCategoryDecision.Cancel;

    public SameCategoryWarningDialog(PackageManifest newPackage, List<PackageManifest> existingInCategory, ThemePalette palette)
    {
        string catName = PackageMetadataHelpers.CategoryDisplayName(newPackage.Category);
        Text = $"Same Category Warning — {catName}";
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(540, 275);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        Font = new Font("Segoe UI", 9.2f);
        NativeUiHelpers.ApplyDarkTitleBar(this, palette.IsDark);

        string existingNames = string.Join(", ", existingInCategory.Select(x => x.Name));
        var overlap = CategoryOverlapDetector.FindAllCategoryOverlaps(existingInCategory.Append(newPackage)).FirstOrDefault();

        var container = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 18, 20, 16) };

        var lblTitle = new Label
        {
            Text = $"Multiple apps in {catName}",
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = 32,
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = palette.Warning,
            AutoEllipsis = true
        };

        var lblBody = new Label
        {
            Text = $"Already selected: {existingNames}\nAdding: {newPackage.Name}\n\n" +
                   $"{overlap?.GuidanceNote ?? "Confirm whether you want both selected or want to replace your previous choice."}",
            UseMnemonic = false,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.2f),
            ForeColor = palette.TextPrimary,
            Padding = new Padding(0, 6, 0, 6)
        };

        var lblHint = new Label
        {
            Text = "Choose 'Replace Previous' to switch, or 'Keep Both' if you want both.",
            UseMnemonic = false,
            Dock = DockStyle.Bottom,
            Height = 26,
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = palette.TextSecondary
        };

        var btnPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 44,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0)
        };

        var btnCancel = NativeUiHelpers.CreateStyledButton("Cancel", palette, width: 92, height: 34);
        btnCancel.Margin = new Padding(8, 0, 0, 0);
        btnCancel.Click += (_, _) => { Decision = SameCategoryDecision.Cancel; Close(); };

        var btnKeep = NativeUiHelpers.CreateStyledButton("Keep Both", palette, width: 108, height: 34);
        btnKeep.Margin = new Padding(8, 0, 0, 0);
        btnKeep.Click += (_, _) => { Decision = SameCategoryDecision.KeepBoth; Close(); };

        var btnReplace = NativeUiHelpers.CreateStyledButton("Replace Previous", palette, primary: true, width: 146, height: 34);
        btnReplace.Margin = new Padding(0);
        btnReplace.Click += (_, _) => { Decision = SameCategoryDecision.ReplacePrevious; Close(); };

        btnPanel.Controls.AddRange(new Control[] { btnCancel, btnKeep, btnReplace });

        // Dock order: Fill first, then Top & Bottom
        container.Controls.Add(lblBody);
        container.Controls.Add(lblTitle);
        container.Controls.Add(lblHint);
        container.Controls.Add(btnPanel);
        Controls.Add(container);

        AcceptButton = btnReplace;
        CancelButton = btnCancel;
    }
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
        Size = new Size(640, 400);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        Font = new Font("Segoe UI", 9.2f);
        NativeUiHelpers.ApplyDarkTitleBar(this, palette.IsDark);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        root.Controls.Add(NativeUiHelpers.CreateLabel("Cannot install undownloaded or unverified applications", 12f, FontStyle.Bold, palette.Warning), 0, 0);

        var explain = NativeUiHelpers.CreateLabel(
            "Nepi Deploy will never silently download missing packages during installation.\nThe following selected applications do not have a complete verified local package on your portable drive:",
            9f, FontStyle.Regular, palette.TextSecondary);
        explain.Padding = new Padding(0, 6, 0, 10);
        root.Controls.Add(explain, 0, 1);

        var grid = NativeUiHelpers.CreateModernGrid(palette);
        grid.Columns.Add("app", "Application");
        grid.Columns.Add("cat", "Category");
        grid.Columns.Add("src", "How to Obtain");
        grid.Columns["app"]!.FillWeight = 36;
        grid.Columns["cat"]!.FillWeight = 24;
        grid.Columns["src"]!.FillWeight = 40;
        foreach (var m in missing)
        {
            bool manual = m.Source.Adapter is "OfficialWebManual" or "NvidiaDriver" or "AmdDriver" or "IntelDriver" || m.Source.ImportOnly;
            grid.Rows.Add(m.Name, PackageMetadataHelpers.CategoryDisplayName(m.Category),
                manual ? "Download from Official Site & Import Local" : "Download via Nepi Deploy Queue");
        }
        root.Controls.Add(grid, 0, 2);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 12, 0, 0) };
        var btnCancel = NativeUiHelpers.CreateStyledButton("Cancel", palette);
        btnCancel.Click += (_, _) => { Decision = MissingPackagesDecision.Cancel; Close(); };

        var btnDownload = NativeUiHelpers.CreateStyledButton("Download Missing Now", palette, primary: true);
        btnDownload.Click += (_, _) => { Decision = MissingPackagesDecision.DownloadMissing; Close(); };

        var btnDeselect = NativeUiHelpers.CreateStyledButton("Deselect Missing & Continue", palette);
        btnDeselect.Enabled = hasReadyApps;
        btnDeselect.Click += (_, _) => { Decision = MissingPackagesDecision.DeselectAndContinue; Close(); };

        btns.Controls.AddRange(new Control[] { btnCancel, btnDownload, btnDeselect });
        root.Controls.Add(btns, 0, 3);

        Controls.Add(root);
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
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
        Text = "Pre-Installation Summary — INSTALL ON DEVICE";
        Size = new Size(760, 520);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        Font = new Font("Segoe UI", 9.2f);
        NativeUiHelpers.ApplyDarkTitleBar(this, palette.IsDark);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 1, RowCount = 5 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        root.Controls.Add(NativeUiHelpers.CreateLabel($"Ready to Install {readyItems.Count} Verified Application(s) Sequentially", 12.5f, FontStyle.Bold), 0, 0);

        bool isAdmin = FileVerificationService.IsRunningAsAdministrator();
        var adminNote = NativeUiHelpers.CreateLabel(
            isAdmin
                ? "Administrator privileges detected. Applications will install sequentially from your local portable library with independent verification."
                : "WARNING: Nepi Deploy is running as Standard User. Most Windows installers require Administrator privileges — restart as Administrator if installs fail.",
            8.8f, FontStyle.Regular, isAdmin ? palette.Success : palette.Warning);
        adminNote.Padding = new Padding(0, 6, 0, 10);
        root.Controls.Add(adminNote, 0, 1);

        var grid = NativeUiHelpers.CreateModernGrid(palette);
        grid.Columns.Add("app", "Application");
        grid.Columns.Add("ver", "Version");
        grid.Columns.Add("type", "Type");
        grid.Columns.Add("sig", "Signature");
        grid.Columns.Add("notes", "License / Notes");
        grid.Columns["app"]!.FillWeight = 26;
        grid.Columns["ver"]!.FillWeight = 13;
        grid.Columns["type"]!.FillWeight = 14;
        grid.Columns["sig"]!.FillWeight = 15;
        grid.Columns["notes"]!.FillWeight = 32;

        foreach (var (m, r) in readyItems)
        {
            var note = new List<string>();
            if (m.License.RequiresCommercialWarning) note.Add(PackageMetadataHelpers.LicenseBadgeText(m.License.Classification));
            if (m.RequiresOnlineActivation) note.Add("Activation required later");
            if (m.InstallCommand.MayRequireReboot) note.Add("May require reboot");
            if (note.Count == 0) note.Add("Offline ready");
            grid.Rows.Add(m.Name, r.Version, m.PackageType.ToString(), r.SignatureStatus.ToString(), string.Join(" • ", note));
        }
        root.Controls.Add(grid, 0, 2);

        var extraPanel = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(0, 8, 0, 6) };

        var overlaps = CategoryOverlapDetector.FindAllCategoryOverlaps(readyItems.Select(x => x.Manifest));
        if (overlaps.Count > 0)
        {
            var overlapSummary = "SAME-CATEGORY WARNING — Multiple applications from the same category are queued:\n" +
                string.Join("\n", overlaps.Select(o =>
                    $"• {o.CategoryName}: {string.Join(", ", o.Packages.Select(p => p.Name))} — {o.GuidanceNote}"));
            var lblOverlap = NativeUiHelpers.CreateLabel(overlapSummary, 8.6f, FontStyle.Bold, palette.Warning);
            lblOverlap.MaximumSize = new Size(710, 0);
            lblOverlap.Padding = new Padding(0, 0, 0, 6);
            extraPanel.Controls.Add(lblOverlap);
        }

        if (excludedItems.Count > 0)
        {
            var exclText = $"Excluded from automatic sequential install ({excludedItems.Count}): " +
                string.Join("; ", excludedItems.Select(x => $"{x.Manifest.Name} ({x.Reason})"));
            var lblExcl = NativeUiHelpers.CreateLabel(exclText, 8.4f, FontStyle.Regular, palette.Warning);
            lblExcl.MaximumSize = new Size(710, 0);
            extraPanel.Controls.Add(lblExcl);
        }

        _chkSilent.Text = "Use validated silent installation arguments where supported";
        _chkSilent.UseMnemonic = false;
        _chkSilent.Checked = true;
        _chkSilent.AutoSize = true;
        _chkSilent.Padding = new Padding(0, 4, 0, 0);
        extraPanel.Controls.Add(_chkSilent);
        root.Controls.Add(extraPanel, 0, 3);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 8, 0, 0) };
        var btnCancel = NativeUiHelpers.CreateStyledButton("Cancel", palette);
        btnCancel.Click += (_, _) => { Confirmed = false; Close(); };

        var btnConfirm = NativeUiHelpers.CreateStyledButton($"Confirm & Install ({readyItems.Count})", palette, primary: true);
        btnConfirm.Enabled = readyItems.Count > 0;
        btnConfirm.Click += (_, _) => { Confirmed = true; Close(); };

        btns.Controls.AddRange(new Control[] { btnCancel, btnConfirm });
        root.Controls.Add(btns, 0, 4);

        Controls.Add(root);
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}

public sealed class FinalInstallReportDialog : Form
{
    public FinalInstallReportDialog(List<InstallHistoryEntry> sessionResults, ReportingAndHistoryService reporting, ThemePalette palette)
    {
        Text = "Final Installation Report — Nepi Deploy";
        Size = new Size(760, 490);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        Font = new Font("Segoe UI", 9.2f);
        NativeUiHelpers.ApplyDarkTitleBar(this, palette.IsDark);

        int okCount = sessionResults.Count(r => r.Status is InstallStatus.InstalledAndVerified or InstallStatus.AlreadyInstalled or InstallStatus.RebootRequired or InstallStatus.ActivationRequired);
        int failCount = sessionResults.Count(r => r.Status == InstallStatus.Failed);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var hdr = NativeUiHelpers.CreateLabel(
            $"Installation Session Complete — {okCount} Succeeded / Verified, {failCount} Failed ({sessionResults.Count} total)",
            12f, FontStyle.Bold, failCount > 0 ? palette.Warning : palette.Success);
        hdr.Padding = new Padding(0, 0, 0, 10);
        root.Controls.Add(hdr, 0, 0);

        var grid = NativeUiHelpers.CreateModernGrid(palette);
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
            grid.Rows[idx].Cells["status"].Style.ForeColor = e.Status switch
            {
                InstallStatus.InstalledAndVerified or InstallStatus.AlreadyInstalled => palette.Success,
                InstallStatus.Failed => palette.Danger,
                _ => palette.Warning
            };
        }
        root.Controls.Add(grid, 0, 1);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 12, 0, 0) };
        var btnClose = NativeUiHelpers.CreateStyledButton("Close", palette, primary: true);
        btnClose.Click += (_, _) => Close();
        var btnHtml = NativeUiHelpers.CreateStyledButton("Export HTML", palette);
        btnHtml.Click += (_, _) => { var p = reporting.ExportInstallationReportHtml(sessionResults); MessageBox.Show(this, $"Saved:\n{p}", "Report Exported"); };
        var btnTxt = NativeUiHelpers.CreateStyledButton("Export TXT", palette);
        btnTxt.Click += (_, _) => { var p = reporting.ExportInstallationReportTxt(sessionResults); MessageBox.Show(this, $"Saved:\n{p}", "Report Exported"); };
        var btnCsv = NativeUiHelpers.CreateStyledButton("Export CSV", palette);
        btnCsv.Click += (_, _) => { var p = reporting.ExportInstallationReportCsv(sessionResults); MessageBox.Show(this, $"Saved:\n{p}", "Report Exported"); };
        btns.Controls.AddRange(new Control[] { btnClose, btnHtml, btnTxt, btnCsv });
        root.Controls.Add(btns, 0, 2);

        Controls.Add(root);
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}
