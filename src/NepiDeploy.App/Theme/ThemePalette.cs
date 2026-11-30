using System.Runtime.InteropServices;
using NepiDeploy.Core;

namespace NepiDeploy.App.Theme;

public sealed class ThemePalette
{
    public Color WindowBg { get; init; }
    public Color SidebarBg { get; init; }
    public Color SurfaceBg { get; init; }
    public Color SurfaceAltBg { get; init; }
    public Color InputBg { get; init; }
    public Color Border { get; init; }
    public Color TextPrimary { get; init; }
    public Color TextSecondary { get; init; }
    public Color Accent { get; init; }
    public Color AccentHover { get; init; }
    public Color Success { get; init; }
    public Color Warning { get; init; }
    public Color Danger { get; init; }
    public Color NavActiveBg { get; init; }
    public bool IsDark { get; init; }

    public static readonly ThemePalette Dark = new()
    {
        IsDark = true,
        WindowBg = Color.FromArgb(17, 21, 28),
        SidebarBg = Color.FromArgb(13, 17, 23),
        SurfaceBg = Color.FromArgb(22, 27, 34),
        SurfaceAltBg = Color.FromArgb(28, 34, 43),
        InputBg = Color.FromArgb(15, 19, 25),
        Border = Color.FromArgb(48, 54, 61),
        TextPrimary = Color.FromArgb(230, 237, 243),
        TextSecondary = Color.FromArgb(139, 148, 158),
        Accent = Color.FromArgb(47, 129, 247),
        AccentHover = Color.FromArgb(74, 148, 255),
        Success = Color.FromArgb(46, 160, 67),
        Warning = Color.FromArgb(210, 153, 34),
        Danger = Color.FromArgb(248, 81, 73),
        NavActiveBg = Color.FromArgb(31, 41, 55)
    };

    public static readonly ThemePalette Light = new()
    {
        IsDark = false,
        WindowBg = Color.FromArgb(244, 246, 249),
        SidebarBg = Color.FromArgb(235, 239, 244),
        SurfaceBg = Color.FromArgb(255, 255, 255),
        SurfaceAltBg = Color.FromArgb(248, 250, 252),
        InputBg = Color.FromArgb(255, 255, 255),
        Border = Color.FromArgb(208, 215, 222),
        TextPrimary = Color.FromArgb(31, 35, 40),
        TextSecondary = Color.FromArgb(99, 108, 118),
        Accent = Color.FromArgb(9, 105, 218),
        AccentHover = Color.FromArgb(33, 125, 235),
        Success = Color.FromArgb(26, 127, 55),
        Warning = Color.FromArgb(154, 103, 0),
        Danger = Color.FromArgb(207, 34, 46),
        NavActiveBg = Color.FromArgb(221, 231, 244)
    };

    public static ThemePalette For(AppTheme theme) => theme == AppTheme.Light ? Light : Dark;
}

public static class NativeUiHelpers
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void ApplyDarkTitleBar(Form form, bool dark)
    {
        try
        {
            int val = dark ? 1 : 0;
            DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref val, sizeof(int));
        }
        catch { }
    }

    public static Button CreateStyledButton(string text, ThemePalette p, bool primary = false, bool danger = false, int width = 0)
    {
        var btn = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            Height = 32,
            AutoSize = width <= 0,
            MinimumSize = width > 0 ? new Size(width, 32) : new Size(92, 32),
            Padding = new Padding(10, 0, 10, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9f, primary ? FontStyle.Bold : FontStyle.Regular),
            BackColor = danger ? p.Danger : (primary ? p.Accent : p.SurfaceAltBg),
            ForeColor = (primary || danger) ? Color.White : p.TextPrimary
        };
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = danger ? p.Danger : (primary ? p.Accent : p.Border);
        btn.FlatAppearance.MouseOverBackColor = danger ? Color.FromArgb(220, 60, 54) : (primary ? p.AccentHover : p.NavActiveBg);
        return btn;
    }

    public static void ApplyThemeRecursive(Control root, ThemePalette p)
    {
        foreach (Control c in root.Controls)
        {
            switch (c)
            {
                case ListView lv:
                    lv.BackColor = p.SurfaceBg;
                    lv.ForeColor = p.TextPrimary;
                    break;
                case TextBox tb:
                    tb.BackColor = p.InputBg;
                    tb.ForeColor = p.TextPrimary;
                    break;
                case RichTextBox rtb:
                    rtb.BackColor = p.InputBg;
                    rtb.ForeColor = p.TextPrimary;
                    break;
                case ComboBox cb:
                    cb.BackColor = p.InputBg;
                    cb.ForeColor = p.TextPrimary;
                    break;
                case NumericUpDown num:
                    num.BackColor = p.InputBg;
                    num.ForeColor = p.TextPrimary;
                    break;
                case CheckBox chk:
                    chk.ForeColor = p.TextPrimary;
                    break;
                case GroupBox gb:
                    gb.ForeColor = p.TextPrimary;
                    break;
                case TabControl tc:
                    tc.BackColor = p.WindowBg;
                    break;
                case TabPage tp:
                    tp.BackColor = p.WindowBg;
                    tp.ForeColor = p.TextPrimary;
                    break;
            }
            if (c.HasChildren)
                ApplyThemeRecursive(c, p);
        }
    }
}

/// <summary>
/// Flicker-free double-buffered ListView supporting VirtualMode for low-RAM catalog browsing.
/// </summary>
public sealed class DoubleBufferedListView : ListView
{
    public DoubleBufferedListView()
    {
        DoubleBuffered = true;
        FullRowSelect = true;
        GridLines = false;
        View = View.Details;
        BorderStyle = BorderStyle.FixedSingle;
        HideSelection = false;
    }
}
