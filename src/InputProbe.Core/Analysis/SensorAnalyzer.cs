namespace InputProbe.Core.Analysis;

public readonly record struct MotionReport(long Ticks, int Dx, int Dy);

public sealed class Stroke
{
    public int Start { get; init; }
    public int End { get; init; } // inclusive
    public double DurationS { get; init; }
    public double NetX { get; init; }
    public double NetY { get; init; }
    public double PathCounts { get; init; }
    public double NetCounts => Math.Sqrt(NetX * NetX + NetY * NetY);
    public double AngleDeg => Math.Atan2(-NetY, NetX) * 180 / Math.PI;
    public double AvgSpeed => DurationS > 0 ? PathCounts / DurationS : 0;   // counts/s
    public double PeakSpeed { get; init; }                                   // counts/s over 4 ms windows
    public double StraightnessPct { get; init; }                             // RMS distance from the fitted line, % of length
    public int Glitches { get; init; }                                       // reversals at speed
    public bool Excluded { get; set; }                                       // left out of the result (see Filter)
}

public sealed class DpiResult
{
    public List<Stroke> Strokes { get; init; } = new();
    public double MeasuredCpi { get; init; }
    public double SpreadPct { get; init; }
    public double? DeviationFromClaimedPct { get; init; }
    public List<Note> Notes { get; init; } = new();
}

public sealed class AccelResult
{
    public List<Stroke> Strokes { get; init; } = new();
    public double SlowSpeedMs { get; init; }
    public double FastSpeedMs { get; init; }
    public double ChangePct { get; init; }       // counts of fast strokes vs slow strokes
    public double SlopePctPerMs { get; init; }   // regression: % change per 1 m/s
    public List<Note> Notes { get; init; } = new();
}

public sealed class TrackingResult
{
    public List<Stroke> Strokes { get; init; } = new();
    public double MedianStraightnessPct { get; init; }
    public double PeakSpeedMs { get; init; }
    public double PeakSpeedCountsS { get; init; }
    public int Glitches { get; init; }
    /// <summary>Long swipes with no movement at all across the swipe — what angle snapping does to a hand.</summary>
    public int AxisLockedStrokes { get; init; }
    /// <summary>In straight swipes along an axis: how often the cross-axis motion flips direction from one moving
    /// report to the next, %. A hand drifts to one side for a while (about half or fewer flips even when random);
    /// a sensor that jitters flips almost every time. NaN when there were too few cross-axis counts to tell.</summary>
    public double CrossFlipPct { get; init; } = double.NaN;
    public int CrossSteps { get; init; }
    public List<Note> Notes { get; init; } = new();
}

/// <summary>Sensor tests from relative mouse counts. They need the user's hand and a ruler; results say so.</summary>
public static class SensorAnalyzer
{
    public const double PauseS = 0.12;
    public const int MinStrokeReports = 15;

    /// <summary>Splits motion into strokes separated by pauses longer than <see cref="PauseS"/>.</summary>
    public static List<Stroke> Segment(IReadOnlyList<MotionReport> r, long freq, double minCounts = 50)
    {
        Guard.Frequency(freq);
        r = Guard.InTimeOrder(r, m => m.Ticks);
        var strokes = new List<Stroke>();
        int start = -1;
        for (int i = 0; i <= r.Count; i++)
        {
            bool boundary = i == r.Count || (start >= 0 && (r[i].Ticks - r[i - 1].Ticks) / (double)freq > PauseS);
            if (i < r.Count && start < 0) { start = i; continue; }
            if (!boundary) continue;
            int end = i - 1;
            // Back-and-forth movement without a pause is several passes: split it at the turning points.
            foreach (var (a, b) in SplitAtReversals(r, start, end))
            {
                if (b - a + 1 < MinStrokeReports) continue;
                var s = Build(r, a, b, freq);
                if (s.PathCounts >= minCounts) strokes.Add(s);
            }
            start = i < r.Count ? i : -1;
        }
        return strokes;
    }

    /// <summary>Cuts the movement before the first pause (head) and after the last pause (tail).</summary>
    public static List<MotionReport> TrimAtPauses(IReadOnlyList<MotionReport> r, bool head, bool tail, long freq)
    {
        int from = 0, to = r.Count - 1;
        long pause = (long)(PauseS * freq);
        if (head) { int i = 1; while (i < r.Count && r[i].Ticks - r[i - 1].Ticks <= pause) i++; from = i; }
        if (tail) { int i = r.Count - 1; while (i > from && r[i].Ticks - r[i - 1].Ticks <= pause) i--; to = i - 1; }
        return from > to ? new List<MotionReport>() : r.Skip(from).Take(to - from + 1).ToList();
    }

    public const double ReversalMinCounts = 40;
    public const double ReversalFraction = 0.05;

    /// <summary>
    /// Zig-zag split along the segment's dominant axis: a turning point is confirmed once the position has come back
    /// from its extreme by more than max(40 counts, 5 % of the leg so far), so hand tremor at a stop does not split.
    /// </summary>
    public static List<(int Start, int End)> SplitAtReversals(IReadOnlyList<MotionReport> r, int start, int end)
    {
        var legs = new List<(int, int)>();
        if (start < 0 || end < start) return legs;
        double sx = 0, sy = 0;
        for (int i = start; i <= end; i++) { sx += Math.Abs(r[i].Dx); sy += Math.Abs(r[i].Dy); }
        bool useX = sx >= sy;

        int legStart = start;
        double pos = 0, legOrigin = 0, extreme = 0;
        int extremeIdx = start;
        int dir = 0;
        for (int i = start; i <= end; i++)
        {
            pos += useX ? r[i].Dx : r[i].Dy;
            if (dir == 0)
            {
                if (Math.Abs(pos - legOrigin) >= ReversalMinCounts) { dir = Math.Sign(pos - legOrigin); extreme = pos; extremeIdx = i; }
                continue;
            }
            if ((pos - extreme) * dir > 0) { extreme = pos; extremeIdx = i; continue; }
            double back = (extreme - pos) * dir;
            double leg = Math.Abs(extreme - legOrigin);
            if (back > Math.Max(ReversalMinCounts, ReversalFraction * leg))
            {
                legs.Add((legStart, extremeIdx));
                legStart = extremeIdx + 1;
                legOrigin = extreme;
                dir = -dir;
                // The new leg's extreme so far is the current position.
                extreme = pos;
                extremeIdx = i;
            }
        }
        legs.Add((legStart, end));
        return legs;
    }

    private static Stroke Build(IReadOnlyList<MotionReport> r, int start, int end, long freq)
    {
        double x = 0, y = 0, path = 0;
        var xs = new List<double>(end - start + 2) { 0 };
        var ys = new List<double>(end - start + 2) { 0 };
        for (int i = start; i <= end; i++)
        {
            x += r[i].Dx; y += r[i].Dy;
            path += Math.Sqrt((double)r[i].Dx * r[i].Dx + (double)r[i].Dy * r[i].Dy);
            xs.Add(x); ys.Add(y);
        }
        double dur = (r[end].Ticks - r[start].Ticks) / (double)freq;

        // Straightness: RMS perpendicular distance from the start→end line, relative to length.
        double len = Math.Sqrt(x * x + y * y);
        double rms = 0;
        if (len > 0)
        {
            double ux = x / len, uy = y / len, sum = 0;
            for (int k = 0; k < xs.Count; k++) { double d = xs[k] * uy - ys[k] * ux; sum += d * d; }
            rms = Math.Sqrt(sum / xs.Count) / len * 100;
        }

        // Peak speed over 4 ms windows, and reversals while moving fast.
        double peak = 0;
        long win = Math.Max(1, freq * 4 / 1000);
        // A report carries the motion since the report before it, so the motion over [t(j), t(i)] is the sum over
        // reports j+1..i: acc never includes r[j] itself.
        static double Mag(MotionReport m) => Math.Sqrt((double)m.Dx * m.Dx + (double)m.Dy * m.Dy);
        int j = start; double acc = 0;
        for (int i = start + 1; i <= end; i++)
        {
            acc += Mag(r[i]);
            while (j < i && r[i].Ticks - r[j].Ticks > win) { j++; acc -= Mag(r[j]); }
            double span = (r[i].Ticks - r[j].Ticks) / (double)freq;
            if (span >= 0.002 && i - j >= 3) peak = Math.Max(peak, acc / span);
        }

        int glitches = 0;
        if (len > 0)
        {
            double ux = x / len, uy = y / len;
            double fast = peak * 0.5;
            j = start; acc = 0;
            for (int i = start + 1; i <= end; i++)
            {
                double along = r[i].Dx * ux + r[i].Dy * uy;
                acc += Mag(r[i]);
                while (j < i && r[i].Ticks - r[j].Ticks > win) { j++; acc -= Mag(r[j]); }
                double span = (r[i].Ticks - r[j].Ticks) / (double)freq;
                double speed = span > 0 ? acc / span : 0;
                // A single report pointing backwards by several counts between forward reports while the stroke runs
                // fast: the sensor lost tracking. A hand turning around moves backwards over many reports instead.
                if (i == start || i == end || along >= -3 || speed <= fast || peak <= 0) continue;
                double prev = r[i - 1].Dx * ux + r[i - 1].Dy * uy;
                double next = r[i + 1].Dx * ux + r[i + 1].Dy * uy;
                if (prev > 0 && next > 0) glitches++;
            }
        }

        return new Stroke
        {
            Start = start, End = end, DurationS = dur, NetX = x, NetY = y, PathCounts = path,
            PeakSpeed = peak, StraightnessPct = rms, Glitches = glitches,
        };
    }

    /// <summary>
    /// Real CPI: the user moves the mouse a known distance (along a ruler, between two stops), several times.
    /// Each stroke gives counts per inch; the result is their median.
    /// </summary>
    public static DpiResult MeasureDpi(IReadOnlyList<MotionReport> r, long freq, double distanceCm, int claimedDpi = 0)
    {
        var all = Segment(r, freq);
        var notes = new List<Note>();
        var strokes = Filter(all, maxDeviation: 0.15, notes);
        ArgumentOutOfRangeException.ThrowIfNegative(claimedDpi);
        if (strokes.Count == 0 || !(distanceCm > 0) || !double.IsFinite(distanceCm))
        {
            notes.Insert(0, Note.Of(NoteLevel.Warning, "dpi.none"));
            return new DpiResult { Strokes = all, Notes = notes };
        }
        double inches = distanceCm / 2.54;
        var cpis = strokes.Select(s => s.NetCounts / inches).OrderBy(v => v).ToList();
        double median = Stats.Percentile(cpis, 50);
        double spread = cpis.Count > 1 ? (cpis[^1] - cpis[0]) / median * 100 : 0;

        if (strokes.Count < 3) notes.Add(Note.Of(NoteLevel.Warning, "dpi.few", strokes.Count));
        if (spread > 6) notes.Add(Note.Of(NoteLevel.Warning, "dpi.spread", Math.Round(spread, 1)));

        double? dev = null;
        if (claimedDpi > 0)
        {
            dev = (median / claimedDpi - 1) * 100;
            double abs = Math.Abs(dev.Value);
            notes.Add(abs <= 3 ? Note.Of(NoteLevel.Good, "dpi.match", Math.Round(dev.Value, 1))
                : abs <= 8 ? Note.Of(NoteLevel.Warning, "dpi.off", Math.Round(dev.Value, 1))
                : Note.Of(NoteLevel.Problem, "dpi.faroff", Math.Round(dev.Value, 1)));
        }
        notes.Add(Note.Of(NoteLevel.Info, "dpi.hand"));
        return new DpiResult { Strokes = all, MeasuredCpi = median, SpreadPct = spread, DeviationFromClaimedPct = dev, Notes = notes };
    }

    /// <summary>
    /// Marks passes that cannot be a ruler pass: not straight (net / path below 0.9), or a length far from the median
    /// of the straight ones (a pass that did not reach the stop, the move to a button). Returns the kept passes.
    /// </summary>
    public static List<Stroke> Filter(List<Stroke> strokes, double maxDeviation, List<Note> notes)
    {
        foreach (var s in strokes) s.Excluded = s.PathCounts <= 0 || s.NetCounts / s.PathCounts < 0.9;
        var straight = strokes.Where(s => !s.Excluded).ToList();
        if (straight.Count > 0)
        {
            double median = Stats.Median(straight.Select(s => s.NetCounts));
            foreach (var s in straight) if (Math.Abs(s.NetCounts / median - 1) > maxDeviation) s.Excluded = true;
        }
        int excluded = strokes.Count(s => s.Excluded);
        if (excluded > 0) notes.Add(Note.Of(NoteLevel.Info, "sensor.excluded", excluded, strokes.Count));
        return strokes.Where(s => !s.Excluded).ToList();
    }

    /// <summary>
    /// Acceleration: the user moves between the same two physical stops, slowly and fast. Without acceleration every
    /// stroke has the same number of counts. Compares the fastest third with the slowest third and fits a line.
    /// </summary>
    public static AccelResult MeasureAcceleration(IReadOnlyList<MotionReport> r, long freq, double cpi)
    {
        Guard.NonNegative(cpi, nameof(cpi)); // 0 = unknown
        var all = Segment(r, freq);
        var notes = new List<Note>();
        // Wider tolerance than the DPI test: a real acceleration changes the count, and must not be filtered away.
        var strokes = Filter(all, maxDeviation: 0.35, notes);
        if (strokes.Count < 6)
        {
            notes.Insert(0, Note.Of(NoteLevel.Warning, "accel.few", strokes.Count));
            return new AccelResult { Strokes = all, Notes = notes };
        }
        var bySpeed = strokes.OrderBy(s => s.AvgSpeed).ToList();
        int third = Math.Max(2, bySpeed.Count / 3);
        var slow = bySpeed.Take(third).ToList();
        var fast = bySpeed.Skip(bySpeed.Count - third).ToList();
        double slowCounts = Stats.Median(slow.Select(s => s.NetCounts));
        double fastCounts = Stats.Median(fast.Select(s => s.NetCounts));
        double change = (fastCounts / slowCounts - 1) * 100;

        double toMs = cpi > 0 ? 0.0254 / cpi : 0;
        var xs = strokes.Select(s => s.AvgSpeed * (toMs > 0 ? toMs : 1)).ToList();
        var ys = strokes.Select(s => (s.NetCounts / slowCounts - 1) * 100).ToList();
        var (slope, _) = Stats.LinearFit(xs, ys);

        double slowSpeed = Stats.Median(slow.Select(s => s.AvgSpeed)) * toMs;
        double fastSpeed = Stats.Median(fast.Select(s => s.AvgSpeed)) * toMs;
        if (fastSpeed > 0 && slowSpeed > 0 && fastSpeed / slowSpeed < 2.5) notes.Add(Note.Of(NoteLevel.Warning, "accel.narrow"));

        // Passes at the same speed should have the same count. If even they differ a lot, the stops were not fixed
        // and a difference between slow and fast passes cannot be told from the hand.
        double noise = Math.Max(Spread(slow), Spread(fast));
        bool noisy = noise > 4;
        if (noisy) notes.Add(Note.Of(NoteLevel.Warning, "accel.noisy", Math.Round(noise, 1)));

        double abs = Math.Abs(change);
        notes.Add(abs < Math.Max(2, noisy ? noise : 0) ? Note.Of(NoteLevel.Good, "accel.none", Math.Round(change, 1))
            : abs < 5 || noisy ? Note.Of(NoteLevel.Warning, "accel.maybe", Math.Round(change, 1))
            : Note.Of(NoteLevel.Problem, change > 0 ? "accel.positive" : "accel.negative", Math.Round(change, 1)));
        notes.Add(Note.Of(NoteLevel.Info, "accel.os"));

        return new AccelResult
        {
            Strokes = all, SlowSpeedMs = slowSpeed, FastSpeedMs = fastSpeed, ChangePct = change,
            SlopePctPerMs = toMs > 0 ? slope : 0, Notes = notes,
        };
    }

    /// <summary>Coefficient of variation of the passes' counts, in %.</summary>
    private static double Spread(List<Stroke> s)
    {
        if (s.Count < 2) return 0;
        var v = s.Select(x => x.NetCounts).ToList();
        return Stats.StdDev(v) / v.Average() * 100;
    }

    /// <summary>Straight swipes, then fast swipes: straightness, peak speed and tracking losses.</summary>
    public static TrackingResult MeasureTracking(IReadOnlyList<MotionReport> r, long freq, double cpi)
    {
        Guard.NonNegative(cpi, nameof(cpi)); // 0 = unknown
        r = Guard.InTimeOrder(r, m => m.Ticks); // stroke indices refer to this order
        var strokes = Segment(r, freq);
        var notes = new List<Note>();
        if (strokes.Count == 0)
        {
            notes.Add(Note.Of(NoteLevel.Warning, "track.none"));
            return new TrackingResult { Notes = notes };
        }
        double toMs = cpi > 0 ? 0.0254 / cpi : 0;
        double peak = strokes.Max(s => s.PeakSpeed);
        int glitches = strokes.Sum(s => s.Glitches);
        double straight = Stats.Median(strokes.Select(s => s.StraightnessPct));

        if (glitches == 0) notes.Add(Note.Of(NoteLevel.Good, "track.noglitch"));
        else notes.Add(Note.Of(NoteLevel.Problem, "track.glitch", glitches));
        notes.Add(straight < 1.5 ? Note.Of(NoteLevel.Good, "track.straight", Math.Round(straight, 2))
            : Note.Of(NoteLevel.Info, "track.curvy", Math.Round(straight, 2)));
        if (toMs == 0) notes.Add(Note.Of(NoteLevel.Info, "track.nocpi"));

        // Angle snapping straightens lines near an axis. A hand cannot swipe thousands of counts without drifting
        // across: at 400 DPI 2000 counts is 13 cm, and a hand wanders millimetres — tens of counts — over that.
        // Swipes where the cross axis never moved at all are therefore counted; two or more is reported.
        int locked = strokes.Count(s => IsAxisLocked(r, s));
        if (locked >= 2) notes.Add(Note.Of(NoteLevel.Warning, "track.snapping", locked, strokes.Count(s => s.PathCounts >= MinSnapCounts)));
        var (flipPct, crossSteps) = CrossFlips(r, strokes);
        if (crossSteps >= MinCrossSteps && flipPct >= JitterFlipPct) notes.Add(Note.Of(NoteLevel.Warning, "track.jitter", Math.Round(flipPct), crossSteps));

        return new TrackingResult
        {
            Strokes = strokes, MedianStraightnessPct = straight, PeakSpeedCountsS = peak,
            PeakSpeedMs = peak * toMs, Glitches = glitches, AxisLockedStrokes = locked, Notes = notes,
            CrossFlipPct = crossSteps >= MinCrossSteps ? flipPct : double.NaN, CrossSteps = crossSteps,
        };
    }

    public const double MinSnapCounts = 2000;
    public const int MinCrossSteps = 100;
    /// <summary>A real hand flipped the cross axis in 0.2 % of 2338 steps (straight swipes, LAMZU 1K, 2858 DPI);
    /// noise that flips back and forth goes towards 100 %. 40 % keeps a wide margin on both sides.</summary>
    public const double JitterFlipPct = 40;

    /// <summary>Over straight swipes (within 15° of an axis, ≥1000 counts, straightness under 1.5 %): the share of
    /// consecutive non-zero cross-axis reports whose sign differs, and how many such reports there were.</summary>
    public static (double FlipPct, int Steps) CrossFlips(IReadOnlyList<MotionReport> r, IEnumerable<Stroke> strokes)
    {
        int steps = 0, pairs = 0, flips = 0;
        foreach (var s in strokes)
        {
            if (s.NetCounts < 1000 || s.StraightnessPct >= 1.5) continue;
            double angle = Math.Atan2(Math.Abs(s.NetY), Math.Abs(s.NetX)) * 180 / Math.PI; // 0 = along X, 90 = along Y
            bool alongX = angle <= 15, alongY = angle >= 75;
            if (!alongX && !alongY) continue;
            int last = 0;
            for (int i = s.Start; i <= s.End && i < r.Count; i++)
            {
                int c = Math.Sign(alongX ? r[i].Dy : r[i].Dx);
                if (c == 0) continue;
                steps++;
                if (last != 0) { pairs++; if (c != last) flips++; }
                last = c;
            }
        }
        return (pairs == 0 ? 0 : 100.0 * flips / pairs, steps);
    }

    /// <summary>A long swipe whose cross axis (the one it moved less along) reported motion in at most 1 % of its
    /// reports and ended within 2 counts of where it started.</summary>
    public static bool IsAxisLocked(IReadOnlyList<MotionReport> r, Stroke s)
    {
        if (s.PathCounts < MinSnapCounts) return false;
        bool alongX = Math.Abs(s.NetX) >= Math.Abs(s.NetY);
        int moving = 0, cross = 0;
        long crossNet = 0;
        for (int i = s.Start; i <= s.End && i < r.Count; i++)
        {
            if (r[i].Dx == 0 && r[i].Dy == 0) continue;
            moving++;
            int c = alongX ? r[i].Dy : r[i].Dx;
            if (c != 0) cross++;
            crossNet += c;
        }
        return moving >= 50 && cross <= moving / 100 && Math.Abs(crossNet) <= 2;
    }
}
