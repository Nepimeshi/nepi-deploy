using System.Diagnostics;
using NepiDeploy.App.Theme;

namespace NepiDeploy.App.Dialogs;

/// <summary>
/// High-DPI-safe Support / Donation dialog using Dock-first layout and a spacious modern DataGridView
/// so all 5 cryptocurrency networks, full receiving addresses, and Copy buttons render cleanly at any DPI.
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
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(NativeUiHelpers.S(this, 860), NativeUiHelpers.S(this, 490));
        MinimumSize = new Size(NativeUiHelpers.S(this, 720), NativeUiHelpers.S(this, 420));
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

        // Bottom: Feedback + Action Buttons (always pinned & visible!)
        var bottomWrap = new Panel { Dock = DockStyle.Bottom, Height = NativeUiHelpers.S(this, 78) };

        _lblFeedback.Text = "Click Copy on any row to copy the exact receiving address to your clipboard.";
        _lblFeedback.UseMnemonic = false;
        _lblFeedback.Dock = DockStyle.Top;
        _lblFeedback.Height = NativeUiHelpers.S(this, 26);
        _lblFeedback.ForeColor = palette.TextSecondary;
        _lblFeedback.TextAlign = ContentAlignment.MiddleLeft;

        var btnBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = NativeUiHelpers.S(this, 44),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, NativeUiHelpers.S(this, 4), 0, 0)
        };
        var btnClose = NativeUiHelpers.CreateStyledButton("Close", palette, primary: true, height: NativeUiHelpers.S(this, 36));
        btnClose.Margin = new Padding(NativeUiHelpers.S(this, 10), 0, 0, 0);
        btnClose.Click += (_, _) => Close();

        var btnGitHub = NativeUiHelpers.CreateStyledButton("GitHub Page", palette, height: NativeUiHelpers.S(this, 36));
        btnGitHub.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo { FileName = "https://github.com/Nepimeshi/nepi-deploy", UseShellExecute = true }); } catch { }
        };
        btnBar.Controls.AddRange(new Control[] { btnClose, btnGitHub });
        bottomWrap.Controls.Add(_lblFeedback);
        bottomWrap.Controls.Add(btnBar);

        // Top: Title + Intro
        var topWrap = new Panel { Dock = DockStyle.Top, Height = NativeUiHelpers.S(this, 96) };
        var lblTitle = new Label
        {
            Text = "Support Nepi Deploy Development",
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = NativeUiHelpers.S(this, 34),
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = palette.TextPrimary
        };
        var lblIntro = new Label
        {
            Text = "Nepi Deploy is built for PC technicians and IT support workflows. Optional cryptocurrency contributions help maintain catalog adapters, updates, and testing. Always double-check the exact network before sending.",
            UseMnemonic = false,
            Dock = DockStyle.Fill,
            ForeColor = palette.TextSecondary,
            Padding = new Padding(0, NativeUiHelpers.S(this, 4), 0, NativeUiHelpers.S(this, 8))
        };
        topWrap.Controls.Add(lblIntro);
        topWrap.Controls.Add(lblTitle);

        // Center: Spacious Modern Dark DataGridView with ALL 5 Wallets + Copy Button Column
        var grid = NativeUiHelpers.CreateModernGrid(palette, readOnly: true);
        grid.ColumnHeadersHeight = NativeUiHelpers.S(this, 38);
        grid.RowTemplate.Height = NativeUiHelpers.S(this, 42);

        var colCoin = new DataGridViewTextBoxColumn { Name = "coin", HeaderText = "Asset", FillWeight = 10 };
        colCoin.DefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        var colNet = new DataGridViewTextBoxColumn { Name = "net", HeaderText = "Network", FillWeight = 26 };
        colNet.DefaultCellStyle.ForeColor = palette.TextSecondary;
        var colAddr = new DataGridViewTextBoxColumn { Name = "addr", HeaderText = "Receiving Address", FillWeight = 50 };
        colAddr.DefaultCellStyle.Font = new Font("Consolas", 9.2f);
        var colCopy = new DataGridViewButtonColumn
        {
            Name = "copy",
            HeaderText = "Action",
            Text = "Copy",
            UseColumnTextForButtonValue = true,
            FlatStyle = FlatStyle.Flat,
            FillWeight = 14
        };
        colCopy.DefaultCellStyle.BackColor = palette.SurfaceAltBg;
        colCopy.DefaultCellStyle.ForeColor = palette.Mint;
        colCopy.DefaultCellStyle.SelectionBackColor = palette.MintSoftBg;
        colCopy.DefaultCellStyle.SelectionForeColor = palette.Mint;
        colCopy.DefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);

        grid.Columns.AddRange(colCoin, colNet, colAddr, colCopy);
        foreach (var (coin, net, addr) in SupportWallets)
        {
            int idx = grid.Rows.Add(coin, net, addr);
            grid.Rows[idx].Height = NativeUiHelpers.S(this, 42);
            grid.Rows[idx].Tag = (coin, net, addr);
        }

        grid.CellContentClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == 3 && grid.Rows[e.RowIndex].Tag is ValueTuple<string, string, string> w)
            {
                Clipboard.SetText(w.Item3);
                _lblFeedback.Text = $"Copied {w.Item1} ({w.Item2}) address to clipboard!";
                _lblFeedback.ForeColor = palette.Mint;
            }
        };

        // Dock order: Fill first, then Top & Bottom
        host.Controls.Add(grid);
        host.Controls.Add(topWrap);
        host.Controls.Add(bottomWrap);
        Controls.Add(host);

        AcceptButton = btnClose;
        CancelButton = btnClose;
    }
}
