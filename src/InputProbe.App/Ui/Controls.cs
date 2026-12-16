using System.ComponentModel;
using System.Drawing.Drawing2D;
using InputProbe.Core.History;
using InputProbe.Core.Localization;

namespace InputProbe.App.Ui;

internal static class Shapes
{
    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2;
        if (radius <= 0 || r.Width < d || r.Height < d) { p.AddRectangle(r); return p; }
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Color Mix(Color a, Color b, double t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
}

public enum ButtonKind { Primary, Secondary }

/// <summary>A flat, rounded button that follows the theme, with hover and pressed states.</summary>
public sealed class ModernButton : Button
{
    private bool _hover, _down;

    public ModernButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        UseMnemonic = false;
        Padding = new Padding(14, 5, 14, 5);
        Cursor = Cursors.Hand;
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ButtonKind Kind { get; set; } = ButtonKind.Secondary;

    public override Size GetPreferredSize(Size proposed)
    {
        var t = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        return new Size(t.Width + Padding.Horizontal + 4, Math.Max(32, t.Height + Padding.Vertical + 6));
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = Theme.P;
        g.Clear(Parent?.BackColor ?? p.Back);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bool primary = Kind == ButtonKind.Primary;
        Color back, fore, border;
        if (!Enabled)
        {
            back = p.Surface;
            fore = Shapes.Mix(p.Muted, p.Back, 0.35);
            border = Shapes.Mix(p.Border, p.Back, 0.4);
        }
        else if (primary)
        {
            back = _down ? Shapes.Mix(p.Accent, Color.Black, 0.18) : _hover ? Shapes.Mix(p.Accent, Color.White, 0.12) : p.Accent;
            fore = Color.White;
            border = back;
        }
        else
        {
            back = _down ? Shapes.Mix(p.Surface, p.Text, 0.12) : _hover ? Shapes.Mix(p.Surface, p.Text, 0.06) : p.Surface;
            fore = p.Text;
            border = _hover ? Shapes.Mix(p.Border, p.Text, 0.25) : p.Border;
        }
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Shapes.Rounded(r, 6);
        using var b = new SolidBrush(back);
        g.FillPath(b, path);
        using var pen = new Pen(border);
        g.DrawPath(pen, path);
        if (Focused && ShowFocusCues)
        {
            using var focus = new Pen(Shapes.Mix(p.Accent, p.Back, 0.3), 1.5f);
            using var inner = Shapes.Rounded(new RectangleF(2.5f, 2.5f, Width - 5.5f, Height - 5.5f), 4);
            g.DrawPath(focus, inner);
        }
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }
}

/// <summary>
/// A rounded panel with padding: the page's sections sit in cards on a slightly darker page background.
/// Children are docked to the top in the order they are added (first added = top).
/// </summary>
public sealed class Card : Panel
{
    public Card()
    {
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        Dock = DockStyle.Top;
        AutoSize = false; // the height is computed in OnLayout: WinForms' AutoSize does not shrink back reliably
        Padding = new Padding(14, 10, 14, 12);
        BackColor = Theme.P.Back;
    }

    private bool _sizing;

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_sizing) return;
        int h = Padding.Vertical;
        foreach (Control child in Controls) if (child.Visible) h += child.Height;
        if (h != Height)
        {
            _sizing = true;
            Height = h;
            _sizing = false;
        }
    }

    /// <summary>Adds controls top to bottom.</summary>
    public Card With(params Control[] children)
    {
        foreach (var c in children)
        {
            c.Dock = DockStyle.Top;
            Controls.Add(c);
            c.BringToFront(); // later children go below earlier ones
        }
        return this;
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        int max = Math.Max(240, ClientSize.Width - Padding.Horizontal - 16);
        foreach (var l in Descendants(this).OfType<Label>().Where(l => l.Tag as string == "wrap"))
            if (l.MaximumSize.Width != max) l.MaximumSize = new Size(max, 0);
    }

    private static IEnumerable<Control> Descendants(Control c)
    {
        foreach (Control child in c.Controls)
        {
            yield return child;
            foreach (var d in Descendants(child)) yield return d;
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.P.Surface);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Shapes.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 10);
        using var b = new SolidBrush(Theme.P.Back);
        g.FillPath(b, path);
        using var pen = new Pen(Theme.P.Border);
        g.DrawPath(pen, path);
    }

    protected override void OnPaint(PaintEventArgs e) { }
}

/// <summary>A gap between cards.</summary>
public sealed class Spacer : Panel
{
    public Spacer(int height = 12) { Dock = DockStyle.Top; Height = height; }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Parent?.BackColor ?? Theme.P.Surface);
}

/// <summary>One number with its name: name small and muted on top, the value large below.</summary>
public sealed class Tile : Control
{
    public Tile()
    {
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        Size = new Size(168, 64);
        Margin = new Padding(0, 0, 10, 10);
        AccessibleRole = AccessibleRole.StaticText;
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Caption { get; set; } = "";
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Value { get; set; } = "";
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? ValueColor { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = Theme.P;
        g.Clear(Parent?.BackColor ?? p.Back);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Shapes.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8);
        using var b = new SolidBrush(p.Surface);
        g.FillPath(b, path);
        TextRenderer.DrawText(g, Caption, UiKit.Small, new Rectangle(10, 7, Width - 16, 18), p.Muted, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, Value, UiKit.Make(14f, true), new Rectangle(10, 26, Width - 16, Height - 30), ValueColor ?? p.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

/// <summary>A wrapping grid of tiles built from a result's headline numbers.</summary>
public sealed class TileGrid : FlowLayoutPanel
{
    public TileGrid()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        WrapContents = true;
        Dock = DockStyle.Top;
        Padding = new Padding(0, 4, 0, 0);
        BackColor = Theme.P.Back;
    }

    /// <summary>Shows the metrics, reusing the existing tiles: the click and keyboard pages call this four times a
    /// second while recording, and tiles taken out of Controls keep their window handle until disposed.</summary>
    public void Show(IEnumerable<Metric> metrics, Func<Metric, Color?>? color = null)
    {
        var shown = metrics.Where(m => !double.IsNaN(m.Value)).ToList();
        SuspendLayout();
        while (Controls.Count > shown.Count)
        {
            var extra = Controls[Controls.Count - 1];
            Controls.RemoveAt(Controls.Count - 1);
            extra.Dispose();
        }
        for (int i = 0; i < shown.Count; i++)
        {
            var m = shown[i];
            string unit = m.Unit.Length == 0 ? "" : m.Unit.StartsWith('/') ? m.Unit : " " + m.Unit;
            string value = m.Value.ToString(m.Format, L.Culture) + unit;
            var c = color?.Invoke(m);
            if (i < Controls.Count && Controls[i] is Tile t)
            {
                if (t.Caption == m.Name && t.Value == value && t.ValueColor == c) continue;
                t.Caption = m.Name; t.Value = value; t.ValueColor = c;
                t.AccessibleName = m.Name + ": " + value;
                t.Invalidate();
            }
            else Controls.Add(new Tile { Caption = m.Name, Value = value, ValueColor = c, AccessibleName = m.Name + ": " + value });
        }
        ResumeLayout(true);
    }
}

/// <summary>The Delivery score as a ring: the arc fills to score / 10 and takes the score's colour.</summary>
public sealed class ScoreRing : Control
{
    private double? _score;
    private string _caption = "Delivery score";

    public ScoreRing()
    {
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        Size = new Size(132, 132);
        Margin = new Padding(0, 0, 18, 0);
    }

    public void Set(double? score, string caption = "Delivery score")
    {
        _score = score; _caption = caption;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = caption + ": " + (score is double s ? s.ToString("0.0", L.Culture) + " / 10" : "—");
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = Theme.P;
        g.Clear(Parent?.BackColor ?? p.Back);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int size = Math.Min(Width, Height) - 12;
        var r = new Rectangle((Width - size) / 2, 6, size, size);
        using var track = new Pen(p.Surface, 10);
        g.DrawEllipse(track, r);
        Color c = _score is double s ? UiKit.ForScore(s) : p.Muted;
        if (_score is double v && v > 0)
        {
            using var arc = new Pen(c, 10) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(arc, r, -90, (float)(Math.Clamp(v, 0, 10) / 10 * 360));
        }
        string text = _score is double t ? t.ToString("0.0", L.Culture) : "—";
        TextRenderer.DrawText(g, text, UiKit.Huge, new Rectangle(r.X, r.Y + r.Height / 2 - 26, r.Width, 40), _score.HasValue ? c : p.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, _caption, UiKit.Small, new Rectangle(r.X, r.Y + r.Height / 2 + 14, r.Width, 18), p.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Left navigation: an icon (Segoe MDL2 Assets) and a title per page, a highlight on the selected one.</summary>
public sealed class NavRail : Control
{
    public sealed record Item(string Glyph, Func<string> Title);

    private readonly List<Item> _items = new();
    private int _selected, _hover = -1;
    private const int RowH = 44, Top0 = 12;
    private static readonly Font Icons = new("Segoe MDL2 Assets", 13f);

    public event Action<int>? SelectedChanged;

    public NavRail()
    {
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        Dock = DockStyle.Left;
        Width = 214;
        TabStop = true;
        AccessibleRole = AccessibleRole.PageTabList;
    }

    public void Add(string glyph, Func<string> title) { _items.Add(new Item(glyph, title)); Invalidate(); }

    public int Count => _items.Count;
    public string TitleAt(int i) => _items[i].Title();
    public Rectangle RowBounds(int i) => new(8, Top0 + i * RowH, Width - 16, RowH - 4);

    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    /// <summary>Screen readers see the menu as a tab list with one tab per page, the open one selected.</summary>
    protected override AccessibleObject CreateAccessibilityInstance() => new RailAccessible(this);

    private sealed class RailAccessible : ControlAccessibleObject
    {
        private readonly NavRail _rail;
        public RailAccessible(NavRail rail) : base(rail) => _rail = rail;
        public override AccessibleRole Role => AccessibleRole.PageTabList;
        public override int GetChildCount() => _rail.Count;
        public override AccessibleObject? GetChild(int index) => index >= 0 && index < _rail.Count ? new TabAccessible(_rail, this, index) : null;
        public override AccessibleObject? GetFocused() => _rail.Focused ? GetChild(_rail.Selected) : null;
        public override AccessibleObject? GetSelected() => GetChild(_rail.Selected);
    }

    private sealed class TabAccessible : AccessibleObject
    {
        private readonly NavRail _rail;
        private readonly AccessibleObject _parent;
        private readonly int _index;
        public TabAccessible(NavRail rail, AccessibleObject parent, int index) { _rail = rail; _parent = parent; _index = index; }
        public override string? Name => _rail.TitleAt(_index);
        public override AccessibleRole Role => AccessibleRole.PageTab;
        public override AccessibleObject Parent => _parent;
        public override Rectangle Bounds => _rail.RectangleToScreen(_rail.RowBounds(_index));
        public override string DefaultAction => L.T("a11y.open");
        public override AccessibleStates State
        {
            get
            {
                var s = AccessibleStates.Selectable | AccessibleStates.Focusable;
                if (_index == _rail.Selected) s |= AccessibleStates.Selected;
                if (_index == _rail.Selected && _rail.Focused) s |= AccessibleStates.Focused;
                return s;
            }
        }
        public override void DoDefaultAction() => _rail.Selected = _index;
        public override void Select(AccessibleSelection flags) { if ((flags & (AccessibleSelection.TakeSelection | AccessibleSelection.TakeFocus)) != 0) _rail.Selected = _index; }
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Selected
    {
        get => _selected;
        set
        {
            if (value == _selected || value < 0 || value >= _items.Count) return;
            _selected = value;
            Invalidate();
            SelectedChanged?.Invoke(value);
            // Tell a screen reader which tab is now selected (and focused, when the menu has focus).
            AccessibilityNotifyClients(AccessibleEvents.Selection, value);
            if (Focused) AccessibilityNotifyClients(AccessibleEvents.Focus, value);
        }
    }

    private int IndexAt(int y) => y < Top0 ? -1 : (y - Top0) / RowH is var i && i < _items.Count ? i : -1;

    protected override void OnMouseMove(MouseEventArgs e) { int i = IndexAt(e.Y); if (i != _hover) { _hover = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { int i = IndexAt(e.Y); if (i >= 0) { Focus(); Selected = i; } base.OnMouseDown(e); }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Down) Selected = Math.Min(_items.Count - 1, _selected + 1);
        if (e.KeyCode == Keys.Up) Selected = Math.Max(0, _selected - 1);
        if (e.KeyCode == Keys.Home) Selected = 0;
        if (e.KeyCode == Keys.End) Selected = _items.Count - 1;
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = Theme.P;
        g.Clear(p.Surface);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int i = 0; i < _items.Count; i++)
        {
            var row = new Rectangle(8, Top0 + i * RowH, Width - 16, RowH - 4);
            bool sel = i == _selected, hov = i == _hover;
            if (sel || hov)
            {
                using var path = Shapes.Rounded(row, 8);
                using var b = new SolidBrush(sel ? p.Back : Shapes.Mix(p.Surface, p.Text, 0.05));
                g.FillPath(b, path);
            }
            if (sel)
            {
                using var bar = new SolidBrush(p.Accent);
                using var barPath = Shapes.Rounded(new RectangleF(row.Left + 2, row.Top + 10, 4, row.Height - 20), 2);
                g.FillPath(bar, barPath);
            }
            var color = sel ? p.Accent : p.Text;
            TextRenderer.DrawText(g, _items[i].Glyph, Icons, new Rectangle(row.Left + 14, row.Top, 28, row.Height), color,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, _items[i].Title(), sel ? UiKit.Bold : UiKit.Base, new Rectangle(row.Left + 50, row.Top, row.Width - 54, row.Height), sel ? p.Text : Shapes.Mix(p.Text, p.Muted, 0.35),
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (sel && Focused)
            {
                // Keyboard focus is visible: an outline around the selected row.
                using var focus = new Pen(p.Accent, 1.5f) { DashStyle = DashStyle.Dash };
                using var fp = Shapes.Rounded(new RectangleF(row.Left + 1, row.Top + 1, row.Width - 2, row.Height - 2), 8);
                g.DrawPath(focus, fp);
            }
        }
        using var line = new Pen(p.Border);
        g.DrawLine(line, Width - 1, 0, Width - 1, Height);
    }
}

/// <summary>
/// A drop-down list painted entirely in theme colours: the closed box (text, border, chevron) and the open list.
/// The standard ComboBox keeps a light arrow button in dark mode and ignores colour changes made while it is open.
/// </summary>
public sealed class ThemedCombo : ComboBox
{
    private const int WM_PAINT = 0x000F;
    private bool _hover;

    public ThemedCombo()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        FlatStyle = FlatStyle.Flat;
        ItemHeight = 22;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); ItemHeight = Math.Max(20, Font.Height + 6); }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var p = Theme.P;
        bool selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
        using var back = new SolidBrush(selected ? p.Accent : p.Input);
        e.Graphics.FillRectangle(back, e.Bounds);
        TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font, Rectangle.Inflate(e.Bounds, -4, 0),
            selected ? Color.White : p.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != WM_PAINT) return;
        // Paint over the whole closed box after Windows has drawn it.
        using var g = Graphics.FromHwnd(Handle);
        var p = Theme.P;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var back = new SolidBrush(Enabled ? p.Input : p.Surface)) g.FillRectangle(back, 0, 0, Width, Height);
        using (var border = new Pen(Focused || _hover ? Shapes.Mix(p.Border, p.Accent, 0.6) : p.Border)) g.DrawRectangle(border, r);
        int arrowW = 22;
        var textRect = new Rectangle(6, 0, Width - arrowW - 8, Height);
        TextRenderer.DrawText(g, SelectedIndex >= 0 ? GetItemText(SelectedItem) : Text, Font, textRect, Enabled ? p.Text : p.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        // Chevron
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float cx = Width - arrowW / 2f - 2, cy = Height / 2f;
        using var pen = new Pen(Enabled ? p.Muted : Shapes.Mix(p.Muted, p.Back, 0.5), 1.6f);
        g.DrawLines(pen, new[] { new PointF(cx - 4, cy - 2), new PointF(cx, cy + 2), new PointF(cx + 4, cy - 2) });
    }
}

/// <summary>
/// Sends the mouse wheel to the window under the cursor instead of the focused one (WinForms' default), so a page
/// scrolls when the pointer is over it. A control that does not scroll passes the wheel on to its parent itself.
/// </summary>
public sealed class WheelUnderCursor : IMessageFilter
{
    private const int WM_MOUSEWHEEL = 0x020A, WM_MOUSEHWHEEL = 0x020E;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Point p);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg != WM_MOUSEWHEEL && m.Msg != WM_MOUSEHWHEEL) return false;
        var target = WindowFromPoint(Cursor.Position);
        if (target == IntPtr.Zero || target == m.HWnd) return false;
        GetWindowThreadProcessId(target, out uint pid);
        if (pid != (uint)Environment.ProcessId) return false; // only within InputProbe
        SendMessage(target, m.Msg, m.WParam, m.LParam);
        return true;
    }
}
