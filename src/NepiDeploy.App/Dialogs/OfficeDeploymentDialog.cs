using NepiDeploy.App.Theme;
using NepiDeploy.Core;
using NepiDeploy.Core.Models;
using NepiDeploy.Install;

namespace NepiDeploy.App.Dialogs;

/// <summary>
/// Dedicated Microsoft Office Deployment Tool (ODT) offline configuration builder dialog.
/// Generates configuration.xml, pulls full offline source (Mode A), or deploys offline from local source (Mode B).
/// </summary>
public sealed class OfficeDeploymentDialog : Form
{
    private readonly AppServices _svc;
    private readonly ComboBox _cmbProduct = new();
    private readonly ComboBox _cmbChannel = new();
    private readonly ComboBox _cmbArch = new();
    private readonly ComboBox _cmbLang = new();
    private readonly CheckBox _chkProject = new();
    private readonly CheckBox _chkVisio = new();
    private readonly CheckBox _chkSilent = new();
    private readonly TextBox _txtXmlPreview = new();
    private readonly Label _lblExisting = new();
    private readonly Label _lblStatus = new();

    public OfficeDeploymentDialog(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        Text = "Microsoft Office Offline Deployment Builder (Official ODT)";
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(NativeUiHelpers.S(this, 860), NativeUiHelpers.S(this, 620));
        MinimumSize = new Size(NativeUiHelpers.S(this, 720), NativeUiHelpers.S(this, 500));
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        Font = new Font("Segoe UI", 9.2f);

        NativeUiHelpers.ApplyDarkTitleBar(this, palette.IsDark);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 5
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var existing = svc.Verifier.DetectExistingOffice();
        _lblExisting.Text = existing.IsInstalled
            ? $"Detected Existing Office: {existing.ProductReleaseIds} (v{existing.Version}, {existing.Platform}, {existing.ClientCulture})"
            : "Detected Existing Office: None detected on this computer.";
        _lblExisting.AutoSize = true;
        _lblExisting.ForeColor = existing.IsInstalled ? palette.Warning : palette.Success;
        _lblExisting.Padding = new Padding(0, 0, 0, 8);
        root.Controls.Add(_lblExisting, 0, 0);

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 4,
            RowCount = 3
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        _cmbProduct.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbProduct.Dock = DockStyle.Fill;
        _cmbProduct.Items.AddRange(new object[]
        {
            "ProPlus2024Volume",
            "Standard2024Volume",
            "HomeBusiness2024Retail",
            "O365ProPlusRetail",
            "O365BusinessRetail",
            "ProPlus2021Volume",
            "Standard2021Volume",
            "ProPlus2019Volume"
        });
        _cmbProduct.SelectedIndex = 0;

        _cmbChannel.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbChannel.Dock = DockStyle.Fill;
        _cmbChannel.Items.AddRange(new object[]
        {
            "PerpetualVL2024",
            "Current",
            "MonthlyEnterprise",
            "SemiAnnual",
            "PerpetualVL2021",
            "PerpetualVL2019"
        });
        _cmbChannel.SelectedIndex = 0;

        _cmbArch.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbArch.Dock = DockStyle.Fill;
        _cmbArch.Items.AddRange(new object[] { "64-bit (x64)", "32-bit (x86)" });
        _cmbArch.SelectedIndex = 0;

        _cmbLang.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbLang.Dock = DockStyle.Fill;
        _cmbLang.Items.AddRange(new object[] { "en-US", "es-ES", "fr-FR", "de-DE", "pt-BR", "ar-SA", "tr-TR", "ja-JP", "zh-CN" });
        _cmbLang.SelectedIndex = 0;

        _chkProject.Text = "Include Project Pro 2024";
        _chkProject.AutoSize = true;
        _chkVisio.Text = "Include Visio Pro 2024";
        _chkVisio.AutoSize = true;
        _chkSilent.Text = "Silent Offline Install (Display=None)";
        _chkSilent.Checked = true;
        _chkSilent.AutoSize = true;

        grid.Controls.Add(new Label { Text = "Office Edition:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, 0, 0);
        grid.Controls.Add(_cmbProduct, 1, 0);
        grid.Controls.Add(new Label { Text = "Update Channel:", AutoSize = true, Padding = new Padding(10, 6, 0, 0) }, 2, 0);
        grid.Controls.Add(_cmbChannel, 3, 0);

        grid.Controls.Add(new Label { Text = "Architecture:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, 0, 1);
        grid.Controls.Add(_cmbArch, 1, 1);
        grid.Controls.Add(new Label { Text = "Language:", AutoSize = true, Padding = new Padding(10, 6, 0, 0) }, 2, 1);
        grid.Controls.Add(_cmbLang, 3, 1);

        var optFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 6, 0, 6) };
        optFlow.Controls.AddRange(new Control[] { _chkProject, _chkVisio, _chkSilent });
        grid.Controls.Add(optFlow, 0, 2);
        grid.SetColumnSpan(optFlow, 4);

        root.Controls.Add(grid, 0, 1);

        _txtXmlPreview.Multiline = true;
        _txtXmlPreview.ReadOnly = true;
        _txtXmlPreview.ScrollBars = ScrollBars.Both;
        _txtXmlPreview.Dock = DockStyle.Fill;
        _txtXmlPreview.Font = new Font("Consolas", 9.5f);
        root.Controls.Add(_txtXmlPreview, 0, 2);

        _lblStatus.Text = "Note: Uses official Microsoft ODT only. Valid Microsoft license/subscription required for activation.";
        _lblStatus.AutoSize = true;
        _lblStatus.ForeColor = palette.TextSecondary;
        _lblStatus.Padding = new Padding(0, 8, 0, 8);
        root.Controls.Add(_lblStatus, 0, 3);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        var btnClose = NativeUiHelpers.CreateStyledButton("Close", palette);
        btnClose.Click += (_, _) => Close();

        var btnSaveXml = NativeUiHelpers.CreateStyledButton("Save configuration.xml", palette);
        btnSaveXml.Click += (_, _) =>
        {
            var path = _svc.Office.SaveConfigurationXml(ReadOptions(), out var dir);
            _lblStatus.Text = $"Saved XML to {path}. Ready for ODT /download or /configure.";
        };

        var btnDownloadSource = NativeUiHelpers.CreateStyledButton("Download Full Offline Source", palette, primary: true);
        btnDownloadSource.Click += async (_, _) => await DownloadOfflineSourceAsync(btnDownloadSource);

        var btnDeployLocal = NativeUiHelpers.CreateStyledButton("Deploy from Local Source (Offline)", palette);
        btnDeployLocal.Click += async (_, _) => await DeployLocalOfflineAsync(btnDeployLocal);

        actions.Controls.AddRange(new Control[] { btnClose, btnDeployLocal, btnDownloadSource, btnSaveXml });
        root.Controls.Add(actions, 0, 4);

        Controls.Add(root);
        NativeUiHelpers.ApplyThemeRecursive(this, palette);

        _cmbProduct.SelectedIndexChanged += (_, _) => { AutoSelectChannel(); RefreshXmlPreview(); };
        _cmbChannel.SelectedIndexChanged += (_, _) => RefreshXmlPreview();
        _cmbArch.SelectedIndexChanged += (_, _) => RefreshXmlPreview();
        _cmbLang.SelectedIndexChanged += (_, _) => RefreshXmlPreview();
        _chkProject.CheckedChanged += (_, _) => RefreshXmlPreview();
        _chkVisio.CheckedChanged += (_, _) => RefreshXmlPreview();
        _chkSilent.CheckedChanged += (_, _) => RefreshXmlPreview();

        RefreshXmlPreview();
    }

    private void AutoSelectChannel()
    {
        var prod = _cmbProduct.SelectedItem?.ToString() ?? "";
        if (prod.Contains("2024Volume")) _cmbChannel.SelectedItem = "PerpetualVL2024";
        else if (prod.Contains("2021Volume")) _cmbChannel.SelectedItem = "PerpetualVL2021";
        else if (prod.Contains("2019Volume")) _cmbChannel.SelectedItem = "PerpetualVL2019";
        else _cmbChannel.SelectedItem = "Current";
    }

    private OfficeDeploymentOptions ReadOptions() => new()
    {
        ProductId = _cmbProduct.SelectedItem?.ToString() ?? "ProPlus2024Volume",
        Channel = _cmbChannel.SelectedItem?.ToString() ?? "PerpetualVL2024",
        Architecture = _cmbArch.SelectedIndex == 1 ? ArchitectureType.X86 : ArchitectureType.X64,
        LanguageId = _cmbLang.SelectedItem?.ToString() ?? "en-US",
        IncludeProject = _chkProject.Checked,
        IncludeVisio = _chkVisio.Checked,
        SilentDisplay = _chkSilent.Checked,
        DisableUpdatesDuringOfflineInstall = true
    };

    private void RefreshXmlPreview()
    {
        var opts = ReadOptions();
        var dir = _svc.Office.GetOfficeSourceDirectory(opts);
        _txtXmlPreview.Text = _svc.Office.GenerateConfigurationXml(opts, dir);
    }

    private async Task DownloadOfflineSourceAsync(Button btn)
    {
        // Locate downloaded ODT executable or let technician pick it
        var odtRecord = _svc.Storage.LoadDownloadedLibrary()
            .FirstOrDefault(r => r.PackageType == PackageType.OfficeDeploymentTool && !r.IsDirectoryPackage);

        string? odtExe = odtRecord != null ? _svc.Storage.ResolveRelativePath(odtRecord.RelativePath) : null;
        if (string.IsNullOrWhiteSpace(odtExe) || !File.Exists(odtExe))
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Select official Microsoft Office Deployment Tool (officedeploymenttool_*.exe or setup.exe)",
                Filter = "Executable (*.exe)|*.exe"
            };
            if (ofd.ShowDialog(this) != DialogResult.OK) return;
            odtExe = ofd.FileName;
        }

        btn.Enabled = false;
        _lblStatus.Text = "Downloading complete Office offline source via official Microsoft ODT (this may take several minutes)...";
        try
        {
            var res = await _svc.Office.DownloadOfflineOfficeSourceAsync(odtExe, ReadOptions(), _svc.Settings.Mode);
            _lblStatus.Text = res.Message;
            MessageBox.Show(this, res.Message, "Office Offline Source", MessageBoxButtons.OK,
                res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        finally
        {
            btn.Enabled = true;
        }
    }

    private async Task DeployLocalOfflineAsync(Button btn)
    {
        var opts = ReadOptions();
        var dir = _svc.Office.GetOfficeSourceDirectory(opts);
        if (!Directory.Exists(Path.Combine(dir, "Office", "Data")))
        {
            using var fbd = new FolderBrowserDialog { Description = "Select local downloaded Office source folder containing setup.exe and Office\\Data" };
            if (fbd.ShowDialog(this) != DialogResult.OK) return;
            dir = fbd.SelectedPath;
        }

        var confirm = MessageBox.Show(this,
            $"Deploy Microsoft Office offline from:\n{dir}\n\nNo internet connection will be used for installation. Continue?",
            "Confirm Offline Office Deployment", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        btn.Enabled = false;
        _lblStatus.Text = "Installing Office from local offline source...";
        try
        {
            var (rc, msg) = await _svc.Office.DeployOfflineFromLocalSourceAsync(dir, opts);
            _lblStatus.Text = msg;
            MessageBox.Show(this, msg, "Office Deployment Result", MessageBoxButtons.OK,
                rc == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Error);
        }
        finally
        {
            btn.Enabled = true;
        }
    }
}
