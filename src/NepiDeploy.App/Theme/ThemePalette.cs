using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using NepiDeploy.Core;

namespace NepiDeploy.App.Theme;

public sealed class ThemePalette
{
    public Color WindowBg { get; init; }
    public Color SidebarBg { get; init; }
    public Color HeaderBg { get; init; }
    public Color SurfaceBg { get; init; }
    public Color SurfaceAltBg { get; init; }
    public Color InputBg { get; init; }
    public Color Border { get; init; }
    public Color TextPrimary { get; init; }
    public Color TextSecondary { get; init; }
    public Color Accent { get; init; }
    public Color AccentHover { get; init; }
    public Color AccentSoftBg { get; init; }
    public Color Mint { get; init; }
    public Color MintHover { get; init; }
    public Color MintSoftBg { get; init; }
    public Color MintButtonText { get; init; }
    public Color Success { get; init; }
    public Color SuccessSoftBg { get; init; }
    public Color Warning { get; init; }
    public Color WarningSoftBg { get; init; }
    public Color Danger { get; init; }
    public Color DangerSoftBg { get; init; }
    public Color NavActiveBg { get; init; }
    public Color GridRowHover { get; init; }
    public Color UnselectedCircle { get; init; }
    public bool IsDark { get; init; }

    public static readonly ThemePalette Dark = new()
    {
        IsDark = true,
        WindowBg = Color.FromArgb(16, 19, 25),
        SidebarBg = Color.FromArgb(14, 17, 23),
        HeaderBg = Color.FromArgb(16, 19, 25),
        SurfaceBg = Color.FromArgb(26, 30, 39),
        SurfaceAltBg = Color.FromArgb(34, 39, 51),
        InputBg = Color.FromArgb(21, 25, 33),
        Border = Color.FromArgb(42, 48, 62),
        TextPrimary = Color.FromArgb(238, 241, 247),
        TextSecondary = Color.FromArgb(138, 147, 162),
        Accent = Color.FromArgb(107, 182, 255),
        AccentHover = Color.FromArgb(132, 196, 255),
        AccentSoftBg = Color.FromArgb(24, 42, 66),
        Mint = Color.FromArgb(95, 214, 158),
        MintHover = Color.FromArgb(115, 226, 173),
        MintSoftBg = Color.FromArgb(22, 54, 42),
        MintButtonText = Color.FromArgb(12, 24, 19),
        Success = Color.FromArgb(95, 214, 158),
        SuccessSoftBg = Color.FromArgb(22, 54, 42),
        Warning = Color.FromArgb(229, 168, 92),
        WarningSoftBg = Color.FromArgb(58, 42, 27),
        Danger = Color.FromArgb(244, 112, 103),
        DangerSoftBg = Color.FromArgb(62, 29, 34),
        NavActiveBg = Color.FromArgb(34, 40, 53),
        GridRowHover = Color.FromArgb(33, 38, 50),
        UnselectedCircle = Color.FromArgb(112, 120, 136)
    };

    public static readonly ThemePalette Light = new()
    {
        IsDark = false,
        WindowBg = Color.FromArgb(242, 245, 249),
        SidebarBg = Color.FromArgb(236, 240, 246),
        HeaderBg = Color.FromArgb(242, 245, 249),
        SurfaceBg = Color.FromArgb(255, 255, 255),
        SurfaceAltBg = Color.FromArgb(245, 248, 252),
        InputBg = Color.FromArgb(255, 255, 255),
        Border = Color.FromArgb(214, 221, 230),
        TextPrimary = Color.FromArgb(24, 29, 38),
        TextSecondary = Color.FromArgb(100, 110, 125),
        Accent = Color.FromArgb(25, 113, 219),
        AccentHover = Color.FromArgb(42, 130, 236),
        AccentSoftBg = Color.FromArgb(226, 239, 255),
        Mint = Color.FromArgb(30, 166, 106),
        MintHover = Color.FromArgb(24, 148, 93),
        MintSoftBg = Color.FromArgb(222, 245, 234),
        MintButtonText = Color.White,
        Success = Color.FromArgb(26, 145, 92),
        SuccessSoftBg = Color.FromArgb(222, 245, 234),
        Warning = Color.FromArgb(178, 108, 18),
        WarningSoftBg = Color.FromArgb(253, 240, 220),
        Danger = Color.FromArgb(207, 45, 56),
        DangerSoftBg = Color.FromArgb(254, 229, 231),
        NavActiveBg = Color.FromArgb(224, 233, 245),
        GridRowHover = Color.FromArgb(244, 247, 252),
        UnselectedCircle = Color.FromArgb(175, 184, 198)
    };

    public static ThemePalette For(AppTheme theme) => theme == AppTheme.Light ? Light : Dark;
}

public static class NativeUiHelpers
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static int S(Control c, int px96)
    {
        double scale = Math.Max(1.0, (c?.DeviceDpi ?? 96) / 96.0);
        return (int)Math.Round(px96 * scale);
    }

    public static int MeasureWrappedHeight(string text, Font font, int widthPx, int extraPad = 8)
    {
        if (string.IsNullOrEmpty(text) || widthPx <= 20) return font.Height + extraPad;
        var sz = TextRenderer.MeasureText(text, font, new Size(widthPx, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
        return sz.Height + extraPad;
    }

    public static void ApplyDarkTitleBar(Form form, bool dark)
    {
        try
        {
            int val = dark ? 1 : 0;
            DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref val, sizeof(int));
        }
        catch { }
    }

    public static GraphicsPath CreateRoundedRectPath(Rectangle bounds, int radius)
    {
        int d = Math.Max(2, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRoundedRect(Graphics g, Rectangle bounds, int radius, Color fill, Color? border = null, float borderWidth = 1f)
    {
        if (bounds.Width <= 2 || bounds.Height <= 2) return;
        using var path = CreateRoundedRectPath(bounds, radius);
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        if (border.HasValue)
        {
            using var pen = new Pen(border.Value, borderWidth);
            g.DrawPath(pen, path);
        }
    }

    public static void DrawPill(Graphics g, Rectangle rect, string text, Font font, Color bg, Color fg)
    {
        int radius = rect.Height / 2;
        FillRoundedRect(g, rect, radius, bg);
        TextRenderer.DrawText(g, text, font, rect, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    public static void DrawCheckCircle(Graphics g, Rectangle circleRect, bool isChecked, ThemePalette p)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var fill = new SolidBrush(isChecked ? p.Mint : p.UnselectedCircle);
        g.FillEllipse(fill, circleRect);

        if (isChecked)
        {
            using var pen = new Pen(p.MintButtonText, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            float cx = circleRect.X;
            float cy = circleRect.Y;
            float s = circleRect.Width;
            g.DrawLines(pen, new[]
            {
                new PointF(cx + s * 0.27f, cy + s * 0.52f),
                new PointF(cx + s * 0.44f, cy + s * 0.69f),
                new PointF(cx + s * 0.74f, cy + s * 0.34f)
            });
        }
    }

    public static void DrawCubeBrandIcon(Graphics g, Rectangle rect, Color tileBg, Color stroke)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        FillRoundedRect(g, rect, 10, tileBg);

        float cx = rect.X + rect.Width / 2f;
        float cy = rect.Y + rect.Height / 2f;
        float r = rect.Width * 0.28f;

        var top = new PointF(cx, cy - r);
        var right = new PointF(cx + r * 0.9f, cy - r * 0.45f);
        var botRight = new PointF(cx + r * 0.9f, cy + r * 0.52f);
        var bot = new PointF(cx, cy + r);
        var botLeft = new PointF(cx - r * 0.9f, cy + r * 0.52f);
        var left = new PointF(cx - r * 0.9f, cy - r * 0.45f);
        var center = new PointF(cx, cy + r * 0.05f);

        using var pen = new Pen(stroke, 1.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawPolygon(pen, new[] { top, right, botRight, bot, botLeft, left });
        g.DrawLine(pen, left, center);
        g.DrawLine(pen, right, center);
        g.DrawLine(pen, center, bot);
    }

    public static Label CreateLabel(string text, float size = 9.2f, FontStyle style = FontStyle.Regular, Color? color = null)
    {
        var lbl = new Label
        {
            Text = text,
            UseMnemonic = false,
            AutoSize = true,
            Font = new Font("Segoe UI", size, style)
        };
        if (color.HasValue) lbl.ForeColor = color.Value;
        return lbl;
    }

    public static Button CreateStyledButton(string text, ThemePalette p, bool primary = false, bool danger = false, int width = 0, int height = 34)
    {
        var btn = new Button
        {
            Text = text,
            UseMnemonic = false,
            FlatStyle = FlatStyle.Flat,
            Height = height,
            AutoSize = width <= 0,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = width > 0 ? new Size(width, height) : new Size(92, height),
            Padding = new Padding(14, 0, 14, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9f, primary ? FontStyle.Bold : FontStyle.Regular),
            Tag = danger ? "btn-danger" : (primary ? "btn-primary" : "btn-secondary")
        };
        StyleButton(btn, p);
        return btn;
    }

    public static void StyleButton(Button btn, ThemePalette p)
    {
        var kind = btn.Tag as string;
        if (kind == "btn-primary")
        {
            btn.BackColor = p.Mint;
            btn.ForeColor = p.MintButtonText;
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = p.MintHover;
        }
        else if (kind == "btn-danger")
        {
            btn.BackColor = p.Danger;
            btn.ForeColor = Color.White;
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(224, 72, 66);
        }
        else if (kind == "btn-secondary")
        {
            btn.BackColor = p.SurfaceAltBg;
            btn.ForeColor = p.TextPrimary;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = p.Border;
            btn.FlatAppearance.MouseOverBackColor = p.NavActiveBg;
        }
    }

    public static DataGridView CreateModernGrid(ThemePalette p, bool readOnly = true)
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = readOnly,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            EnableHeadersVisualStyles = false,
            BorderStyle = BorderStyle.FixedSingle,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 36,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowTemplate = { Height = 34 }
        };

        typeof(DataGridView).InvokeMember(
            "DoubleBuffered",
            BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.SetProperty,
            null, grid, new object[] { true });

        StyleGrid(grid, p);
        return grid;
    }

    public static void StyleGrid(DataGridView grid, ThemePalette p)
    {
        grid.BackgroundColor = p.SurfaceBg;
        grid.GridColor = p.Border;

        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = p.SurfaceAltBg,
            ForeColor = p.TextSecondary,
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            SelectionBackColor = p.SurfaceAltBg,
            SelectionForeColor = p.TextSecondary,
            Padding = new Padding(10, 0, 10, 0),
            Alignment = DataGridViewContentAlignment.MiddleLeft
        };

        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = p.SurfaceBg,
            ForeColor = p.TextPrimary,
            Font = new Font("Segoe UI", 9.2f),
            SelectionBackColor = p.MintSoftBg,
            SelectionForeColor = p.TextPrimary,
            Padding = new Padding(10, 0, 10, 0)
        };

        grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = p.IsDark ? Color.FromArgb(23, 27, 35) : Color.FromArgb(248, 250, 253),
            ForeColor = p.TextPrimary,
            SelectionBackColor = p.MintSoftBg,
            SelectionForeColor = p.TextPrimary,
            Padding = new Padding(10, 0, 10, 0)
        };
    }

    public static Panel CreateCardPanel(ThemePalette p, Padding? padding = null)
    {
        return new Panel
        {
            BackColor = p.SurfaceBg,
            Padding = padding ?? new Padding(16),
            BorderStyle = BorderStyle.FixedSingle,
            Tag = "card"
        };
    }

    public static void ApplyThemeRecursive(Control root, ThemePalette p)
    {
        foreach (Control c in root.Controls)
        {
            switch (c)
            {
                case DataGridView dgv: StyleGrid(dgv, p); break;
                case Button btn when btn.Tag is string s && s.StartsWith("btn-"): StyleButton(btn, p); break;
                case Panel pnl when Equals(pnl.Tag, "card"): pnl.BackColor = p.SurfaceBg; break;
                case Label lbl:
                    lbl.UseMnemonic = false;
                    if (Equals(lbl.Tag, "secondary")) lbl.ForeColor = p.TextSecondary;
                    else if (Equals(lbl.Tag, "accent")) lbl.ForeColor = p.Accent;
                    else if (Equals(lbl.Tag, "success")) lbl.ForeColor = p.Success;
                    else if (Equals(lbl.Tag, "warning")) lbl.ForeColor = p.Warning;
                    else if (Equals(lbl.Tag, "danger")) lbl.ForeColor = p.Danger;
                    else if (lbl.Tag == null) lbl.ForeColor = p.TextPrimary;
                    break;
                case TextBox tb: tb.BackColor = p.InputBg; tb.ForeColor = p.TextPrimary; break;
                case RichTextBox rtb: rtb.BackColor = p.InputBg; rtb.ForeColor = p.TextPrimary; break;
                case ComboBox cb: cb.BackColor = p.InputBg; cb.ForeColor = p.TextPrimary; break;
                case NumericUpDown num: num.BackColor = p.InputBg; num.ForeColor = p.TextPrimary; break;
                case CheckBox chk: chk.UseMnemonic = false; chk.ForeColor = p.TextPrimary; break;
                case TabControl tc: tc.BackColor = p.WindowBg; break;
                case TabPage tp: tp.BackColor = p.WindowBg; tp.ForeColor = p.TextPrimary; break;
            }
            if (c.HasChildren) ApplyThemeRecursive(c, p);
        }
    }
}
