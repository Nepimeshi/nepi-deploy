using System.Diagnostics;
using NepiDeploy.App.Theme;

namespace NepiDeploy.App.Dialogs;

/// <summary>
/// Optional, completely offline-safe Support / Donation dialog with exact cryptocurrency addresses
/// and one-click clipboard copy. Never makes network calls or displays intrusive prompts.
/// </summary>
public sealed class SupportDialog : Form
{
    private readonly Label _lblFeedback = new();

    private static readonly (string Coin, string Network, string Address)[] SupportWallets =
    {
        ("BTC",  "Bitcoin",                  "bc1q94hhvl2el957z5z5y0tuh2umra5gze2p2uyz07"),
        ("BNB",  "BNB Smart Chain (BEP20)",  "0xcef301F37CBE1a97C8c9130d8401AE24da1072A2"),
        ("ETH",  "Ethereum Mainnet (ERC20)", "0xcef301F37CBE1a97C8c9130d8401AE24da1072A2"),
        ("USDT", "Ethereum Mainnet (ERC20)", "0xcef301F37CBE1a97C8c9130d8401AE24da1072A2"),
        ("USDT", "TRON (TRC20)",             "TUUsKYeifSGDW8LUXhm1CabfxGSYbmjLvR")
    };

    public SupportDialog(ThemePalette palette)
    {
        Text = "Support Nepi Deploy";
        Size = new Size(760, 460);
        MinimumSize = new Size(700, 420);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        Font = new Font("Segoe UI", 9.5f);

        NativeUiHelpers.ApplyDarkTitleBar(this, palette.IsDark);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 1,
            RowCount = 5
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var title = new Label
        {
            Text = "Support Nepi Deploy Development",
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            AutoSize = true
        };
        root.Controls.Add(title, 0, 0);

        var intro = new Label
        {
            Text = "Nepi Deploy is built for PC technicians and IT support workflows. If it saves you time in the field, optional cryptocurrency contributions help maintain catalog adapters, updates, and testing.\nAlways double-check the exact network before sending.",
            AutoSize = true,
            MaximumSize = new Size(700, 0),
            ForeColor = palette.TextSecondary,
            Padding = new Padding(0, 6, 0, 12)
        };
        root.Controls.Add(intro, 0, 1);

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = SupportWallets.Length + 1,
            CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
            BackColor = palette.SurfaceBg
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 185));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));

        AddHeaderCell(grid, "Asset", 0, palette);
        AddHeaderCell(grid, "Network", 1, palette);
        AddHeaderCell(grid, "Receiving Address", 2, palette);
        AddHeaderCell(grid, "Action", 3, palette);

        for (int i = 0; i < SupportWallets.Length; i++)
        {
            var (coin, network, addr) = SupportWallets[i];
            int row = i + 1;
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

            grid.Controls.Add(new Label
            {
                Text = coin,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0)
            }, 0, row);

            grid.Controls.Add(new Label
            {
                Text = network,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0),
                ForeColor = palette.TextSecondary
            }, 1, row);

            var txtAddr = new TextBox
            {
                Text = addr,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 9.2f),
                BackColor = palette.SurfaceBg,
                ForeColor = palette.TextPrimary,
                Margin = new Padding(8, 12, 8, 6)
            };
            grid.Controls.Add(txtAddr, 2, row);

            var btnCopy = NativeUiHelpers.CreateStyledButton("Copy", palette, width: 74);
            btnCopy.Height = 28;
            btnCopy.Margin = new Padding(6, 6, 6, 6);
            btnCopy.Click += (_, _) =>
            {
                Clipboard.SetText(addr);
                _lblFeedback.Text = $"Copied {coin} ({network}) address to clipboard.";
                _lblFeedback.ForeColor = palette.Success;
            };
            grid.Controls.Add(btnCopy, 3, row);
        }

        root.Controls.Add(grid, 0, 2);

        _lblFeedback.Text = "Click Copy next to any address to copy it safely to your clipboard.";
        _lblFeedback.AutoSize = true;
        _lblFeedback.ForeColor = palette.TextSecondary;
        _lblFeedback.Padding = new Padding(0, 10, 0, 8);
        root.Controls.Add(_lblFeedback, 0, 3);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        var btnClose = NativeUiHelpers.CreateStyledButton("Close", palette, primary: true);
        btnClose.Click += (_, _) => Close();
        var btnGitHub = NativeUiHelpers.CreateStyledButton("GitHub Page", palette);
        btnGitHub.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo { FileName = "https://github.com/Nepimeshi/nepi-deploy", UseShellExecute = true }); } catch { }
        };
        footer.Controls.AddRange(new Control[] { btnClose, btnGitHub });
        root.Controls.Add(footer, 0, 4);

        Controls.Add(root);
    }

    private static void AddHeaderCell(TableLayoutPanel grid, string text, int col, ThemePalette palette)
    {
        grid.Controls.Add(new Label
        {
            Text = text,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(8, 6, 4, 6),
            BackColor = palette.SurfaceAltBg,
            ForeColor = palette.TextSecondary
        }, col, 0);
    }
}
