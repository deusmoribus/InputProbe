using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using InputProbe.Core.Analysis;
using InputProbe.Core.Capture;
using InputProbe.Core.Localization;

namespace InputProbe.App.Ui;

/// <summary>
/// Scatter of every interval over time, rendered into a bitmap (hundreds of thousands of points).
/// Wheel zooms the time axis around the cursor, dragging pans, double-click resets. The longest gap is marked.
/// </summary>
public sealed class IntervalChart : Control
{
    private DeliveryResult? _data;
    private Bitmap? _cache;
    private double _x0, _x1;          // visible time window, s
    private int _dragX = -1;
    private double _dragX0, _dragX1;
    private const int PadL = 56, PadR = 10, PadT = 8, PadB = 24;

    public IntervalChart()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        BackColor = Theme.P.ChartBack;
        Font = new Font("Segoe UI", 8.25f);
    }

    public void SetData(DeliveryResult? data)
    {
        _data = data;
        _hover = -1;
        // A screen reader gets the chart's gist as text.
        AccessibleRole = AccessibleRole.Chart;
        AccessibleName = L.T("a11y.chart.intervals");
        AccessibleDescription = data == null ? "" : L.F("a11y.chart.intervals.desc", data.MedianUs, data.Gaps, data.Delayed, data.LongestGapUs / 1000);
        _x0 = 0;
        _x1 = data == null ? 1 : Math.Max(data.DurationS, 0.001);
        Invalidate(true);
    }

    public new void Invalidate(bool dropCache)
    {
        if (dropCache) { _cache?.Dispose(); _cache = null; }
        base.Invalidate();
    }

    protected override void OnResize(EventArgs e) { Invalidate(true); base.OnResize(e); }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _cache?.Dispose(); _cache = null; }
        base.Dispose(disposing);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (_data == null) return;
        int w = Width - PadL - PadR;
        double full = Math.Max(_data.DurationS, 0.001);
        double at = _x0 + Math.Clamp((e.X - PadL) / (double)Math.Max(1, w), 0, 1) * (_x1 - _x0);
        double factor = e.Delta > 0 ? 0.7 : 1 / 0.7;
        double span = Math.Clamp((_x1 - _x0) * factor, Math.Min(0.005, full), full);
        double left = at - (at - _x0) / (_x1 - _x0) * span;
        _x0 = Math.Clamp(left, 0, full - span);
        _x1 = _x0 + span;
        Invalidate(true);
    }

    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _dragX = e.X; _dragX0 = _x0; _dragX1 = _x1; Focus(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _dragX = -1; base.OnMouseUp(e); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragX >= 0 && _data != null)
        {
            int w = Width - PadL - PadR;
            double full = Math.Max(_data.DurationS, 0.001), span = _dragX1 - _dragX0;
            double shift = -(e.X - _dragX) / (double)Math.Max(1, w) * span;
            _x0 = Math.Clamp(_dragX0 + shift, 0, full - span);
            _x1 = _x0 + span;
            _hover = -1;
            Invalidate(true);
        }
        else UpdateHover(e.X);
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (_hover >= 0) { _hover = -1; Invalidate(); }
        base.OnMouseLeave(e);
    }

    private int _hover = -1;

    /// <summary>The report under the cursor: within ±4 px, the longest interval, so a spike is easy to catch.</summary>
    private void UpdateHover(int mouseX)
    {
        int old = _hover;
        _hover = -1;
        var d = _data;
        int w = Width - PadL - PadR;
        if (d != null && d.TimeS.Length > 1 && w > 20 && mouseX >= PadL && mouseX <= PadL + w)
        {
            double perPx = (_x1 - _x0) / w;
            double t = _x0 + (mouseX - PadL) * perPx;
            int lo = Array.BinarySearch(d.TimeS, t - 4 * perPx); if (lo < 0) lo = ~lo;
            int hi = Array.BinarySearch(d.TimeS, t + 4 * perPx); if (hi < 0) hi = ~hi;
            double best = -1;
            for (int i = Math.Max(1, lo); i < Math.Min(hi, d.TimeS.Length); i++)
                if (d.IntervalUs[i] > best) { best = d.IntervalUs[i]; _hover = i; }
        }
        if (_hover != old) Invalidate();
    }

    private static string ClassName(IntervalClass c) => c switch
    {
        IntervalClass.OnTime => "On time", IntervalClass.Late => "Gap", IntervalClass.Delayed => "Delayed",
        IntervalClass.Batched => "Batched", _ => "Slow-movement pause",
    };

    protected override void OnDoubleClick(EventArgs e)
    {
        if (_data != null) { _x0 = 0; _x1 = Math.Max(_data.DurationS, 0.001); Invalidate(true); }
        base.OnDoubleClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.P.ChartBack);
        int w = Width - PadL - PadR, h = Height - PadT - PadB;
        using var axis = new Pen(Theme.P.ChartGrid);
        if (_data == null || _data.TimeS.Length < 2 || w < 20 || h < 20)
        {
            g.DrawRectangle(axis, PadL, PadT, Math.Max(1, w), Math.Max(1, h));
            return;
        }
        var d = _data;
        double T = d.PeriodUs;
        double yMax = Math.Max(3 * T, Math.Min(Math.Max(d.P999Us * 1.3, 3 * T), 12 * T));

        _cache ??= Render(d, w, h, yMax, _x0, _x1);
        g.DrawImageUnscaled(_cache, PadL, PadT);

        using var dash = new Pen(Color.FromArgb(140, Theme.P.Accent)) { DashStyle = DashStyle.Dash };
        g.DrawRectangle(axis, PadL, PadT, w, h);
        using var brush = new SolidBrush(Theme.P.Muted);
        for (int k = 0; k <= (int)(yMax / T); k++)
        {
            if (yMax / T > 8 && k % 2 == 1) continue;
            int y = PadT + h - (int)(k * T / yMax * h);
            if (k == 1) g.DrawLine(dash, PadL, y, PadL + w, y);
            g.DrawString(string.Create(L.Culture, $"{k * T:0}"), Font, brush, 2, y - 7);
        }
        double span = _x1 - _x0;
        double step = NiceStep(span / 8);
        for (double s = Math.Ceiling(_x0 / step) * step; s <= _x1 + 1e-9; s += step)
        {
            int x = PadL + (int)((s - _x0) / span * w);
            g.DrawString(step < 1 ? string.Create(L.Culture, $"{s:0.###} s") : string.Create(L.Culture, $"{s:0} s"), Font, brush, x - 10, PadT + h + 4);
        }

        // Longest gap marker.
        if (d.LongestGapUs > 0 && d.LongestGapAtS >= _x0 && d.LongestGapAtS <= _x1)
        {
            int x = PadL + (int)((d.LongestGapAtS - _x0) / span * w);
            using var red = new Pen(Color.FromArgb(200, Theme.P.Bad), 1.5f) { DashStyle = DashStyle.Dot };
            g.DrawLine(red, x, PadT, x, PadT + h);
            using var rb = new SolidBrush(Theme.P.Bad);
            string label = string.Create(L.Culture, $"{d.LongestGapUs / 1000:0.00} ms");
            var size = g.MeasureString(label, Font);
            float lx = Math.Min(x + 4, PadL + w - size.Width - 2);
            g.DrawString(label, Font, rb, lx, PadT + 2);
        }

        // Hovered report: a ring on the point and its time, interval and class.
        if (_hover > 0 && _hover < d.TimeS.Length && d.TimeS[_hover] >= _x0 && d.TimeS[_hover] <= _x1)
        {
            double v = d.Classes[_hover] == IntervalClass.Batched ? 0 : d.IntervalUs[_hover];
            int px = PadL + (int)((d.TimeS[_hover] - _x0) / span * w);
            int py = PadT + h - (int)(Math.Min(v, yMax) / yMax * h);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var ring = new Pen(Theme.P.Text, 1.5f);
            g.DrawEllipse(ring, px - 4, py - 4, 8, 8);
            string text = string.Create(L.Culture, $"{d.TimeS[_hover]:0.0000} s · {v:0} µs ({v / T:0.00}×) · {ClassName(d.Classes[_hover])}");
            var size = g.MeasureString(text, Font);
            float bx = Math.Clamp(px + 10, PadL + 2, PadL + w - size.Width - 8);
            float by = Math.Clamp(py - size.Height - 10, PadT + 2, PadT + h - size.Height - 6);
            using var back = new SolidBrush(Color.FromArgb(230, Theme.P.Surface));
            using var border = new Pen(Theme.P.Border);
            g.FillRectangle(back, bx - 4, by - 2, size.Width + 8, size.Height + 4);
            g.DrawRectangle(border, bx - 4, by - 2, size.Width + 8, size.Height + 4);
            using var tb = new SolidBrush(Theme.P.Text);
            g.DrawString(text, Font, tb, bx, by);
        }
    }

    private static double NiceStep(double raw)
    {
        if (raw <= 0) return 1;
        double mag = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double n = raw / mag;
        return (n < 1.5 ? 1 : n < 3.5 ? 2 : n < 7.5 ? 5 : 10) * mag;
    }

    private static Bitmap Render(DeliveryResult d, int w, int h, double yMax, double x0, double x1)
    {
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var px = new int[w * h];
        int back = Theme.P.ChartBack.ToArgb();
        Array.Fill(px, back);
        int cOn = Theme.P.Good.ToArgb();
        int cLate = Theme.P.Bad.ToArgb();
        int cSlow = (Theme.IsDark ? Color.FromArgb(95, 98, 105) : Color.FromArgb(170, 170, 175)).ToArgb();
        int cBatch = Theme.P.Accent.ToArgb();
        int cDelayed = Theme.P.Warn.ToArgb();
        double span = Math.Max(1e-9, x1 - x0);

        // Draw quiet classes first so problems stay on top.
        foreach (var pass in new[] { IntervalClass.SlowGap, IntervalClass.OnTime, IntervalClass.Batched, IntervalClass.Delayed, IntervalClass.Late })
        {
            int color = pass switch { IntervalClass.OnTime => cOn, IntervalClass.Late => cLate, IntervalClass.Delayed => cDelayed, IntervalClass.Batched => cBatch, _ => cSlow };
            bool big = pass is IntervalClass.Late or IntervalClass.Delayed || span < 0.5;
            for (int i = 1; i < d.TimeS.Length; i++)
            {
                if (d.Classes[i] != pass) continue;
                double t = d.TimeS[i];
                if (t < x0 || t > x1) continue;
                int x = (int)((t - x0) / span * (w - 1));
                double v = pass == IntervalClass.Batched ? 0 : d.IntervalUs[i];
                int y = h - 1 - (int)(Math.Min(v, yMax) / yMax * (h - 1));
                if (v > yMax) y = 3; // off the scale: keep it visible just below the top border
                Plot(px, w, h, x, y, color, big || v > yMax);
            }
        }
        var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        for (int row = 0; row < h; row++) Marshal.Copy(px, row * w, data.Scan0 + row * data.Stride, w);
        bmp.UnlockBits(data);
        return bmp;
    }

    private static void Plot(int[] px, int w, int h, int x, int y, int color, bool big)
    {
        int r = big ? 1 : 0;
        for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                int xx = x + dx, yy = y + dy;
                if (xx >= 0 && xx < w && yy >= 0 && yy < h) px[yy * w + xx] = color;
            }
    }
}

/// <summary>Histogram of intervals in periods (0…3 T in 0.05 T bins, plus an overflow bin), log-scaled counts.</summary>
public sealed class HistogramChart : Control
{
    public const int Bins = 60;
    private int[] _counts = new int[Bins + 1];
    private const int PadL = 56, PadR = 10, PadT = 8, PadB = 24;

    public HistogramChart()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        Font = new Font("Segoe UI", 8.25f);
    }

    private int[]? _compareA;

    public void SetData(DeliveryResult? d)
    {
        AccessibleRole = AccessibleRole.Chart;
        AccessibleName = L.T("a11y.chart.hist");
        _compareA = null;
        _counts = d == null ? new int[Bins + 1] : Count(d);
        Invalidate();
    }

    /// <summary>Two runs over each other: A (earlier) as an outline, B (later) filled. Heights are shares of each
    /// run's intervals, so runs of different length compare fairly.</summary>
    public void SetCompare(int[] a, int[] b)
    {
        AccessibleRole = AccessibleRole.Chart;
        AccessibleName = L.T("a11y.chart.hist") + " — A / B";
        _compareA = a.Length == Bins + 1 ? a : null;
        _counts = b.Length == Bins + 1 ? b : new int[Bins + 1];
        Invalidate();
    }

    /// <summary>Bins non-batched intervals by their length in periods; the last bin holds everything ≥ 3 T.</summary>
    public static int[] Count(DeliveryResult d) =>
        d.Histogram.Length == Bins + 1 ? d.Histogram : DeliveryAnalyzer.HistogramOf(d.IntervalUs, d.Classes, d.PeriodUs);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.P.ChartBack);
        int w = Width - PadL - PadR, h = Height - PadT - PadB;
        using var axis = new Pen(Theme.P.ChartGrid);
        g.DrawRectangle(axis, PadL, PadT, Math.Max(1, w), Math.Max(1, h));
        if (_compareA != null) { PaintCompare(g, w, h); return; }
        int max = _counts.Max();
        if (max == 0 || w < 20 || h < 20) return;
        double logMax = Math.Log10(max + 1);
        float bw = w / (float)(Bins + 1);
        for (int i = 0; i <= Bins; i++)
        {
            if (_counts[i] == 0) continue;
            float bh = (float)(Math.Log10(_counts[i] + 1) / logMax * h);
            double center = (i + 0.5) * 0.05;
            Color col = i == Bins || center > 1.5 ? Theme.P.Bad : center < 0.5 ? Theme.P.Accent : Theme.P.Good;
            using var b = new SolidBrush(col);
            g.FillRectangle(b, PadL + i * bw + 1, PadT + h - bh, Math.Max(1, bw - 2), bh);
        }
        using var brush = new SolidBrush(Theme.P.Muted);
        foreach (double t in new[] { 0.0, 0.5, 1.0, 1.5, 2.0, 2.5 })
        {
            float x = PadL + (float)(t / 0.05) * bw;
            g.DrawString(string.Create(L.Culture, $"{t:0.0}T"), Font, brush, x - 8, PadT + h + 4);
        }
        g.DrawString("≥3T", Font, brush, PadL + Bins * bw - 6, PadT + h + 4);
        g.DrawString($"{max}", Font, brush, 2, PadT - 2);
        g.DrawString("1", Font, brush, 2, PadT + h - 12);
        using var dash = new Pen(Color.FromArgb(140, Theme.P.Accent)) { DashStyle = DashStyle.Dash };
        float x1 = PadL + (float)(1.0 / 0.05) * bw;
        g.DrawLine(dash, x1, PadT, x1, PadT + h);
    }

    private void PaintCompare(Graphics g, int w, int h)
    {
        var a = _compareA!;
        double ta = a.Sum(), tb = _counts.Sum();
        if (ta == 0 || tb == 0 || w < 20 || h < 20) return;
        const double Floor = 1e-4; // 0.01 %: log scale from there to 100 %
        float Bar(double share) => share <= 0 ? 0 : (float)((Math.Log10(Math.Max(share, Floor)) - Math.Log10(Floor)) / -Math.Log10(Floor) * h);
        float bw = w / (float)(Bins + 1);
        for (int i = 0; i <= Bins; i++)
        {
            double center = (i + 0.5) * 0.05;
            Color col = i == Bins || center > 1.5 ? Theme.P.Bad : center < 0.5 ? Theme.P.Accent : Theme.P.Good;
            float hb = Bar(_counts[i] / tb);
            if (hb > 0) { using var b = new SolidBrush(Color.FromArgb(170, col)); g.FillRectangle(b, PadL + i * bw + 1, PadT + h - hb, Math.Max(1, bw - 2), hb); }
            float ha = Bar(a[i] / ta);
            if (ha > 0) { using var p = new Pen(Theme.P.Text, 1.5f); g.DrawRectangle(p, PadL + i * bw + 1, PadT + h - ha, Math.Max(1, bw - 2), ha); }
        }
        using var brush = new SolidBrush(Theme.P.Muted);
        foreach (double t in new[] { 0.0, 0.5, 1.0, 1.5, 2.0, 2.5 })
            g.DrawString(string.Create(L.Culture, $"{t:0.0}T"), Font, brush, PadL + (float)(t / 0.05) * bw - 8, PadT + h + 4);
        g.DrawString("≥3T", Font, brush, PadL + Bins * bw - 6, PadT + h + 4);
        g.DrawString("100%", Font, brush, 2, PadT - 2);
        g.DrawString(string.Create(L.Culture, $"{Floor * 100:0.##}%"), Font, brush, 2, PadT + h - 12);
        string legend = L.T("hist.hist.legend");
        var size = g.MeasureString(legend, Font);
        g.DrawString(legend, Font, brush, PadL + w - size.Width - 6, PadT + 4);
    }
}

/// <summary>Draws mouse strokes as paths, each in its own colour, scaled to fit.</summary>
public sealed class PathChart : Control
{
    private List<PointF[]> _paths = new();
    private static readonly Color[] Palette = { Color.FromArgb(37, 99, 235), Color.FromArgb(22, 150, 70), Color.FromArgb(200, 90, 20), Color.FromArgb(140, 60, 200), Color.FromArgb(200, 30, 120) };

    public PathChart()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        BackColor = Theme.P.ChartBack;
    }

    public void SetStrokes(IReadOnlyList<MotionReportsSlice> strokes)
    {
        _paths = strokes.Select(s =>
        {
            float x = 0, y = 0;
            var pts = new PointF[s.Count + 1];
            pts[0] = new PointF(0, 0);
            for (int i = 0; i < s.Count; i++) { x += s.Dx(i); y += s.Dy(i); pts[i + 1] = new PointF(x, y); }
            return pts;
        }).ToList();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.P.ChartBack);
        using (var border = new Pen(Theme.P.ChartGrid)) g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        if (_paths.Count == 0) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // Stack strokes vertically so back-and-forth passes don't overlap.
        float rowH = (Height - 20f) / _paths.Count;
        float maxW = _paths.Max(p => p.Max(q => q.X) - p.Min(q => q.X));
        float maxH = _paths.Max(p => p.Max(q => q.Y) - p.Min(q => q.Y));
        float scale = Math.Min((Width - 20f) / Math.Max(1, maxW), rowH * 0.9f / Math.Max(1, maxH));
        scale = Math.Min(scale, (Width - 20f) / Math.Max(1, maxW));
        for (int i = 0; i < _paths.Count; i++)
        {
            var p = _paths[i];
            float minX = p.Min(q => q.X), minY = p.Min(q => q.Y);
            float oy = 10 + i * rowH + (rowH - (p.Max(q => q.Y) - minY) * scale) / 2;
            var pts = p.Select(q => new PointF(10 + (q.X - minX) * scale, oy + (q.Y - minY) * scale)).ToArray();
            using var pen = new Pen(Palette[i % Palette.Length], 1.5f);
            if (pts.Length > 1) g.DrawLines(pen, pts);
        }
    }
}

/// <summary>A contiguous range of motion reports (one stroke).</summary>
public readonly struct MotionReportsSlice
{
    private readonly IReadOnlyList<MotionReport> _src;
    private readonly int _start;
    public int Count { get; }
    public MotionReportsSlice(IReadOnlyList<MotionReport> src, int start, int end) { _src = src; _start = start; Count = end - start + 1; }
    public int Dx(int i) => _src[_start + i].Dx;
    public int Dy(int i) => _src[_start + i].Dy;
}

/// <summary>Live view of both sticks, triggers and buttons of an XInput pad, plus optional range outlines.</summary>
public sealed class PadView : Control
{
    private PadState _s;
    private double[]? _rangeL, _rangeR;
    private readonly Queue<(PointF L, PointF R)> _trail = new();

    public PadView()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        BackColor = Theme.P.ChartBack;
        Font = new Font("Segoe UI", 8.25f);
    }

    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool HasState { get; set; }

    /// <summary>Buttons are HID button numbers, not Xbox names.</summary>
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool GenericButtons { get; set; }

    public void SetState(PadState s)
    {
        _s = s;
        _trail.Enqueue((new PointF(s.LX / 32767f, s.LY / 32767f), new PointF(s.RX / 32767f, s.RY / 32767f)));
        while (_trail.Count > 90) _trail.Dequeue();
        Invalidate();
    }

    public void SetRange(double[]? left, double[]? right) { _rangeL = left; _rangeR = right; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.P.ChartBack);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int size = Math.Min(Height - 40, (Width - 120) / 2);
        if (size < 40) return;
        var l = new Rectangle(10, 10, size, size);
        var r = new Rectangle(30 + size, 10, size, size);
        DrawStick(g, l, _trail.Select(t => t.L), _rangeL, "L");
        DrawStick(g, r, _trail.Select(t => t.R), _rangeR, "R");
        DrawTrigger(g, new Rectangle(r.Right + 20, 26, 18, size - 16), _s.LeftTrigger, "LT");
        DrawTrigger(g, new Rectangle(r.Right + 55, 26, 18, size - 16), _s.RightTrigger, "RT");
        using var b = new SolidBrush(Theme.P.Muted);
        string names = GenericButtons
            ? string.Join(" ", Enumerable.Range(0, 16).Where(i => (_s.Buttons & (1 << i)) != 0).Select(i => (i + 1).ToString())) is var n && n.Length > 0 ? n : "—"
            : ButtonNames(_s.Buttons);
        g.DrawString(HasState ? "Buttons: " + names : "—", Font, b, 10, size + 16);
    }

    private void DrawStick(Graphics g, Rectangle box, IEnumerable<PointF> trail, double[]? range, string label)
    {
        using var border = new Pen(Theme.P.ChartGrid);
        using var cross = new Pen(Theme.P.ChartGrid);
        g.DrawEllipse(border, box);
        g.DrawLine(cross, box.Left, box.Top + box.Height / 2, box.Right, box.Top + box.Height / 2);
        g.DrawLine(cross, box.Left + box.Width / 2, box.Top, box.Left + box.Width / 2, box.Bottom);
        float cx = box.Left + box.Width / 2f, cy = box.Top + box.Height / 2f, rad = box.Width / 2f;
        if (range != null)
        {
            var pts = new List<PointF>();
            for (int i = 0; i < range.Length; i++)
            {
                if (range[i] <= 0) continue;
                double a = -Math.PI + (i + 0.5) * 2 * Math.PI / range.Length;
                pts.Add(new PointF(cx + (float)(Math.Cos(a) * range[i] * rad), cy - (float)(Math.Sin(a) * range[i] * rad)));
            }
            using var rp = new Pen(Color.FromArgb(200, 90, 20), 1.5f);
            if (pts.Count > 2) g.DrawPolygon(rp, pts.ToArray());
        }
        if (!HasState) return;
        var list = trail.ToList();
        using var tp = new Pen(Color.FromArgb(90, 37, 99, 235));
        for (int i = 1; i < list.Count; i++)
            g.DrawLine(tp, cx + list[i - 1].X * rad, cy - list[i - 1].Y * rad, cx + list[i].X * rad, cy - list[i].Y * rad);
        if (list.Count > 0)
        {
            var p = list[^1];
            using var dot = new SolidBrush(Color.FromArgb(37, 99, 235));
            g.FillEllipse(dot, cx + p.X * rad - 5, cy - p.Y * rad - 5, 10, 10);
        }
        using var lb = new SolidBrush(Theme.P.Muted);
        g.DrawString(label, Font, lb, box.Left, box.Top);
    }

    private void DrawTrigger(Graphics g, Rectangle box, byte value, string label)
    {
        using var border = new Pen(Theme.P.ChartGrid);
        g.DrawRectangle(border, box);
        int fill = (int)(value / 255.0 * box.Height);
        using var b = new SolidBrush(Color.FromArgb(22, 150, 70));
        g.FillRectangle(b, box.Left + 1, box.Bottom - fill, box.Width - 1, fill);
        using var lb = new SolidBrush(Theme.P.Muted);
        g.DrawString(label, Font, lb, box.Left - 2, box.Bottom + 2);
        g.DrawString(value.ToString(L.Culture), Font, lb, box.Left - 2, box.Top - 14); // the live value, 0–255
    }

    private static string ButtonNames(ushort b)
    {
        string[] names = { "↑", "↓", "←", "→", "Start", "Back", "LS", "RS", "LB", "RB", "", "", "A", "B", "X", "Y" };
        var on = Enumerable.Range(0, 16).Where(i => (b & (1 << i)) != 0 && names[i] != "").Select(i => names[i]).ToList();
        return on.Count == 0 ? "—" : string.Join(" ", on);
    }
}
