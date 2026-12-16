using System.Drawing.Drawing2D;
using InputProbe.Core.Analysis;
using InputProbe.Core.Localization;

namespace InputProbe.App.Ui;

/// <summary>
/// A tenkeyless ANSI keyboard drawn from a table: keys held now, keys pressed during the test, and keys with
/// chatter or too-short presses, each in its own colour. Key ids are the Keyboard page's: virtual key, plus
/// 0x10000 for the extended (right-hand) variant.
/// </summary>
public sealed class KeyMatrixView : Control
{
    private sealed record Key(string Label, int Id, float X, float Y, float W, int AltId = -1);

    private static readonly List<Key> Keys = BuildLayout();
    private const float Rows = 6.5f, Cols = 18.5f;

    private IReadOnlyCollection<int> _down = Array.Empty<int>();
    private readonly Dictionary<int, SwitchStats> _stats = new();

    private readonly ToolTip _tip = new() { InitialDelay = 150, ReshowDelay = 50, AutoPopDelay = 15000 };
    private Key? _hover;

    public KeyMatrixView()
    {
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        Dock = DockStyle.Top;
        Height = 230;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }

    private (float Size, float Ox, float Oy) Geometry()
    {
        float size = Math.Min((Width - 8) / Cols, (Height - 8) / Rows);
        return (size, (Width - Cols * size) / 2, 4);
    }

    private static RectangleF RectOf(Key k, (float Size, float Ox, float Oy) g) =>
        new(g.Ox + k.X * g.Size + 1.5f, g.Oy + k.Y * g.Size + 1.5f, k.W * g.Size - 3, g.Size - 3);

    private SwitchStats? StatsOf(Key k)
    {
        if (_stats.TryGetValue(k.Id, out var st)) return st;
        return k.AltId >= 0 && _stats.TryGetValue(k.AltId, out st) ? st : null;
    }

    /// <summary>Hovering a key shows its numbers from this test, so no one has to look it up in the table.</summary>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var geo = Geometry();
        var key = geo.Size < 8 ? null : Keys.FirstOrDefault(k => RectOf(k, geo).Contains(e.Location));
        if (key == _hover) return;
        _hover = key;
        if (key == null) { _tip.Hide(this); return; }
        string name = key.Label.Length > 0 ? key.Label : "Space";
        var st = StatsOf(key);
        string text = st is not { Presses: > 0 } ? L.F("km.tip.none", name)
            : L.F("km.tip", name, st.Presses, Ms(st.MedianHoldMs), Ms(st.MinHoldMs), Ms(st.MinReleaseToPressMs), st.Chatter, st.ShortPresses);
        _tip.Show(text, this, e.X + 14, e.Y + 18);
    }

    /// <summary>"57.1 ms", or "—" with no unit when there is no value (one press has no gap).</summary>
    private static string Ms(double v) => double.IsNaN(v) ? "—" : L.F("km.ms", v);

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = null;
        _tip.Hide(this);
    }

    /// <summary>Keys held now, and the per-key results so far (null clears them).</summary>
    public void SetState(IReadOnlyCollection<int> down, SwitchResult? result)
    {
        _down = down.ToList();
        _stats.Clear();
        if (result != null) foreach (var s in result.Switches) _stats[s.Id] = s;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = L.T("a11y.keymap");
        AccessibleDescription = L.F("a11y.keymap.desc", _stats.Count, _stats.Values.Count(s => s.Chatter > 0), _down.Count);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = Theme.P;
        g.Clear(Parent?.BackColor ?? p.Back);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var geo = Geometry();
        float size = geo.Size;
        if (size < 8) return;
        var fontSize = Math.Clamp(size * 0.28f, 6f, 10f);
        using var font = new Font(UiKit.Base.FontFamily, fontSize);
        foreach (var k in Keys)
        {
            var rect = RectOf(k, geo);
            bool held = _down.Contains(k.Id) || (k.AltId >= 0 && _down.Contains(k.AltId));
            var st = StatsOf(k);
            Color fill = held ? p.Accent
                : st is { Chatter: > 0 } ? p.Bad
                : st is { ShortPresses: > 0 } ? p.Warn
                : st is { Presses: > 0 } ? Color.FromArgb(Theme.IsDark ? 90 : 70, p.Good)
                : p.Surface;
            using var path = Shapes.Rounded(rect, Math.Max(2, size * 0.12f));
            using var b = new SolidBrush(fill);
            using var border = new Pen(p.Border);
            g.FillPath(b, path);
            g.DrawPath(border, path);
            var textColor = held || st is { Chatter: > 0 } ? Color.White : p.Text;
            TextRenderer.DrawText(g, k.Label, font, Rectangle.Round(rect), textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    private static List<Key> BuildLayout()
    {
        var keys = new List<Key>();
        const int Ext = 0x10000;
        void Row(float y, float x, params (string L, int Id, float W)[] row)
        {
            foreach (var (l, id, w) in row) { if (id != 0) keys.Add(new Key(l, id, x, y, w)); x += w; }
        }
        (string, int, float) K(string l, int vk, float w = 1) => (l, vk, w);
        (string, int, float) Gap(float w) => ("", 0, w);

        Row(0, 0, K("Esc", 0x1B), Gap(1), K("F1", 0x70), K("F2", 0x71), K("F3", 0x72), K("F4", 0x73), Gap(0.5f),
            K("F5", 0x74), K("F6", 0x75), K("F7", 0x76), K("F8", 0x77), Gap(0.5f), K("F9", 0x78), K("F10", 0x79), K("F11", 0x7A), K("F12", 0x7B),
            Gap(0.25f), K("Prt", 0x2C | Ext), K("Scr", 0x91), K("Pse", 0x13));
        Row(1.25f, 0, K("`", 0xC0), K("1", 0x31), K("2", 0x32), K("3", 0x33), K("4", 0x34), K("5", 0x35), K("6", 0x36), K("7", 0x37),
            K("8", 0x38), K("9", 0x39), K("0", 0x30), K("-", 0xBD), K("=", 0xBB), K("Back", 0x08, 2),
            Gap(0.25f), K("Ins", 0x2D | Ext), K("Hm", 0x24 | Ext), K("PU", 0x21 | Ext));
        Row(2.25f, 0, K("Tab", 0x09, 1.5f), K("Q", 'Q'), K("W", 'W'), K("E", 'E'), K("R", 'R'), K("T", 'T'), K("Y", 'Y'), K("U", 'U'),
            K("I", 'I'), K("O", 'O'), K("P", 'P'), K("[", 0xDB), K("]", 0xDD), K("\\", 0xDC, 1.5f),
            Gap(0.25f), K("Del", 0x2E | Ext), K("End", 0x23 | Ext), K("PD", 0x22 | Ext));
        Row(3.25f, 0, K("Caps", 0x14, 1.75f), K("A", 'A'), K("S", 'S'), K("D", 'D'), K("F", 'F'), K("G", 'G'), K("H", 'H'), K("J", 'J'),
            K("K", 'K'), K("L", 'L'), K(";", 0xBA), K("'", 0xDE), K("Enter", 0x0D, 2.25f));
        Row(4.25f, 0, K("Shift", 0x10, 2.25f), K("Z", 'Z'), K("X", 'X'), K("C", 'C'), K("V", 'V'), K("B", 'B'), K("N", 'N'), K("M", 'M'),
            K(",", 0xBC), K(".", 0xBE), K("/", 0xBF), K("Shift", 0x10 | Ext, 2.75f), Gap(1.25f), K("↑", 0x26 | Ext));
        Row(5.25f, 0, K("Ctrl", 0x11, 1.25f), K("Win", 0x5B | Ext, 1.25f), K("Alt", 0x12, 1.25f), K("", 0x20, 6.25f),
            K("Alt", 0x12 | Ext, 1.25f), K("Win", 0x5C | Ext, 1.25f), K("☰", 0x5D | Ext, 1.25f), K("Ctrl", 0x11 | Ext, 1.25f),
            Gap(0.25f), K("←", 0x25 | Ext), K("↓", 0x28 | Ext), K("→", 0x27 | Ext));

        // Keys that may arrive with or without the extended flag (it depends on the keyboard and the layout):
        // light the key for either id.
        for (int i = 0; i < keys.Count; i++)
        {
            var k = keys[i];
            bool ext = (k.Id & Ext) != 0;
            int vk = k.Id & 0xFFFF;
            bool sided = vk is 0x10 or 0x11 or 0x12; // left and right Shift/Ctrl/Alt have their own ids
            if (!sided) keys[i] = k with { AltId = ext ? vk : vk | Ext };
        }
        return keys;
    }
}
