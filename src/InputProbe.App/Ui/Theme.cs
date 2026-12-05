using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace InputProbe.App.Ui;

public enum ThemeMode { System, Light, Dark }

/// <summary>One palette per theme. Controls are re-coloured by swapping each known colour for its counterpart.</summary>
public sealed record Palette(
    Color Back, Color Surface, Color Text, Color Muted, Color Border, Color Accent,
    Color Good, Color Warn, Color Bad, Color ChartBack, Color ChartGrid, Color HelpBack, Color Input, Color Info);

public static class Theme
{
    public static readonly Palette Light = new(
        Back: Color.White, Surface: Color.FromArgb(243, 244, 246), Text: Color.FromArgb(20, 20, 24), Muted: Color.FromArgb(90, 96, 110),
        Border: Color.FromArgb(210, 212, 218), Accent: Color.FromArgb(37, 99, 235),
        Good: Color.FromArgb(22, 128, 61), Warn: Color.FromArgb(180, 100, 0), Bad: Color.FromArgb(200, 30, 30),
        ChartBack: Color.White, ChartGrid: Color.FromArgb(200, 200, 205), HelpBack: Color.FromArgb(247, 249, 252),
        Input: Color.White, Info: Color.FromArgb(240, 244, 255));

    public static readonly Palette Dark = new(
        Back: Color.FromArgb(30, 31, 34), Surface: Color.FromArgb(43, 45, 49), Text: Color.FromArgb(230, 231, 235), Muted: Color.FromArgb(160, 165, 175),
        Border: Color.FromArgb(70, 72, 78), Accent: Color.FromArgb(96, 150, 255),
        Good: Color.FromArgb(80, 200, 120), Warn: Color.FromArgb(240, 170, 60), Bad: Color.FromArgb(255, 110, 100),
        ChartBack: Color.FromArgb(24, 25, 28), ChartGrid: Color.FromArgb(70, 72, 78), HelpBack: Color.FromArgb(38, 40, 44),
        Input: Color.FromArgb(50, 52, 57), Info: Color.FromArgb(40, 48, 66));

    public static ThemeMode Mode { get; private set; } = ThemeMode.System;
    public static bool IsDark { get; private set; }
    public static Palette P => IsDark ? Dark : Light;
    public static event Action? Changed;

    public static void Set(ThemeMode mode)
    {
        Mode = mode;
        bool dark = mode == ThemeMode.Dark || (mode == ThemeMode.System && SystemPrefersDark());
        IsDark = dark;
        Changed?.Invoke();
    }

    public static bool SystemPrefersDark()
    {
        try { return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is int v && v == 0; }
        catch { return false; }
    }

    private static Color Swap(Color c)
    {
        var from = IsDark ? Light : Dark;
        var to = P;
        var a = from.GetType().GetProperties().Where(p => p.PropertyType == typeof(Color)).ToList();
        foreach (var prop in a)
            if (((Color)prop.GetValue(from)!).ToArgb() == c.ToArgb()) return (Color)prop.GetValue(to)!;
        if (c.ToArgb() == SystemColors.ControlText.ToArgb() || c.ToArgb() == SystemColors.WindowText.ToArgb()) return to.Text;
        if (c.ToArgb() == SystemColors.Window.ToArgb() || c.ToArgb() == SystemColors.Control.ToArgb()) return to.Back;
        return c;
    }

    /// <summary>Re-colours a control tree for the current theme.</summary>
    public static void Apply(Control root)
    {
        Visit(root);
        if (root is Form f) DarkTitleBar(f.Handle, IsDark);
    }

    private static void Visit(Control c)
    {
        switch (c)
        {
            case ModernButton mb:
                mb.Invalidate(); // paints itself from the theme
                break;
            case Button b:
                b.FlatStyle = IsDark ? FlatStyle.Flat : FlatStyle.Standard;
                b.UseVisualStyleBackColor = !IsDark;
                b.BackColor = IsDark ? P.Surface : SystemColors.Control;
                b.ForeColor = P.Text;
                b.FlatAppearance.BorderColor = P.Border;
                break;
            case ThemedCombo tc:
                tc.BackColor = P.Input;
                tc.ForeColor = P.Text;
                tc.Invalidate(); // paints itself from the theme
                break;
            case NumericUpDown nud:
                nud.BackColor = P.Input;
                nud.ForeColor = P.Text;
                nud.BorderStyle = IsDark ? BorderStyle.None : BorderStyle.Fixed3D;
                // The spin buttons cannot be themed; the value still changes with the arrow keys and the mouse wheel.
                if (nud.Controls.Count > 0) nud.Controls[0].Visible = !IsDark;
                break;
            case ComboBox or TextBoxBase:
                c.BackColor = c is RichTextBox ? Swap(c.BackColor) : P.Input;
                c.ForeColor = P.Text;
                if (c is TextBox tb && !tb.Multiline) tb.BorderStyle = BorderStyle.FixedSingle;
                break;
            case ListView lv:
                lv.BackColor = P.Input;
                lv.ForeColor = P.Text;
                lv.GridLines = !IsDark; // system grid lines are always light; in dark mode they glare
                break;
            case TreeView tv:
                tv.BackColor = P.Input;
                tv.ForeColor = P.Text;
                tv.LineColor = P.Border;
                break;
            case LinkLabel ll:
                ll.LinkColor = ll.ActiveLinkColor = P.Accent;
                break;
            case StatusStrip ss:
                ss.BackColor = P.Surface;
                ss.ForeColor = P.Text;
                ss.RenderMode = IsDark ? ToolStripRenderMode.Professional : ToolStripRenderMode.ManagerRenderMode;
                break;
            default:
                c.BackColor = Swap(c.BackColor);
                c.ForeColor = Swap(c.ForeColor);
                break;
        }
        if (c is ListView or TreeView or RichTextBox or TextBoxBase or ScrollableControl && c.IsHandleCreated)
            SetWindowTheme(c.Handle, IsDark ? "DarkMode_Explorer" : "Explorer", null);
        foreach (Control child in c.Controls) Visit(child);
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? app, string? idList);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);

    private static void DarkTitleBar(IntPtr hwnd, bool dark)
    {
        int v = dark ? 1 : 0;
        if (DwmSetWindowAttribute(hwnd, 20, ref v, 4) != 0) DwmSetWindowAttribute(hwnd, 19, ref v, 4); // Windows 10 1809–1909 used 19
        // Windows does not repaint the caption by itself after the change: ask for a frame update and a caption redraw.
        const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20;
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        const int WM_NCACTIVATE = 0x0086;
        bool active = GetForegroundWindow() == hwnd;
        SendMessage(hwnd, WM_NCACTIVATE, active ? IntPtr.Zero : new IntPtr(1), IntPtr.Zero);
        SendMessage(hwnd, WM_NCACTIVATE, active ? new IntPtr(1) : IntPtr.Zero, IntPtr.Zero);
    }
}

/// <summary>A TabControl that paints its own tab headers so they follow the theme.</summary>
public sealed class ThemedTabControl : TabControl
{
    public ThemedTabControl()
    {
        DrawMode = TabDrawMode.OwnerDrawFixed;
        SizeMode = TabSizeMode.Normal;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.P.Back);
        for (int i = 0; i < TabCount; i++)
        {
            var r = GetTabRect(i);
            bool sel = i == SelectedIndex;
            using var back = new SolidBrush(sel ? Theme.P.Back : Theme.P.Surface);
            g.FillRectangle(back, r);
            using var pen = new Pen(Theme.P.Border);
            g.DrawRectangle(pen, r);
            if (sel) { using var acc = new Pen(Theme.P.Accent, 2); g.DrawLine(acc, r.Left + 1, r.Bottom - 1, r.Right - 1, r.Bottom - 1); }
            TextRenderer.DrawText(g, TabPages[i].Text, Font, r, sel ? Theme.P.Text : Theme.P.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
        if (TabCount > 0)
        {
            var page = DisplayRectangle;
            using var pen = new Pen(Theme.P.Border);
            g.DrawRectangle(pen, page.Left - 1, page.Top - 1, page.Width + 1, page.Height + 1);
        }
    }
}
