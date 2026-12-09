using InputProbe.Core.Capture;

namespace InputProbe.Core.Analysis;

public sealed class StickIdle
{
    public double OffsetXPct { get; init; }
    public double OffsetYPct { get; init; }
    public double OffsetPct => Math.Sqrt(OffsetXPct * OffsetXPct + OffsetYPct * OffsetYPct);
    public double NoisePct { get; init; }
    public double MaxPct { get; init; }
}

public sealed class IdleResult
{
    public StickIdle Left { get; init; } = new();
    public StickIdle Right { get; init; } = new();
    public int MaxTriggerAtRest { get; init; }
    public int GhostPresses { get; init; }
    public int Samples { get; init; }
    public List<Note> Notes { get; init; } = new();
}

public sealed class StickRange
{
    public double OuterPct { get; init; }        // median of the per-direction maxima, % of full scale
    public double CircularityErrPct { get; init; }// mean |r/outer − 1| over directions, %
    public double CoveragePct { get; init; }     // directions visited
    /// <summary>The edge follows a square (corners at √2 of the axes), as many drivers and XInput mappings report.
    /// Out-of-round then describes the square, not a fault.</summary>
    public bool SquareOutput { get; init; }
    public double[] BinRadius { get; init; } = new double[RangeAnalyzerBins]; // per 10° direction, fraction of full scale
    public const int RangeAnalyzerBins = 36;
}

public sealed class RangeResult
{
    public StickRange Left { get; init; } = new();
    public StickRange Right { get; init; } = new();
    public int LeftTriggerMax { get; init; }
    public int RightTriggerMax { get; init; }
    public int LeftTriggerSteps { get; init; }
    public int RightTriggerSteps { get; init; }
    /// <summary>Lowest value above 0 the trigger gave: a big first value is a start deadzone (the first part of the
    /// pull does nothing, then the value jumps). 0 when it was not pulled.</summary>
    public int LeftTriggerFirst { get; init; }
    public int RightTriggerFirst { get; init; }
    /// <summary>255 minus the highest value below 255: a big jump is an end deadzone (full value before the end).</summary>
    public int LeftTriggerTopJump { get; init; }
    public int RightTriggerTopJump { get; init; }
    public List<Note> Notes { get; init; } = new();
}

/// <summary>Stick and trigger quality from XInput states. Thresholds are provisional and shown as such.</summary>
public static class GamepadAnalyzer
{
    private const double Full = 32767.0;

    public static IdleResult Idle(IReadOnlyList<PadState> s)
    {
        var notes = new List<Note>();
        if (s.Count < 20)
        {
            notes.Add(Note.Of(NoteLevel.Warning, "pad.idle.few"));
            return new IdleResult { Samples = s.Count, Notes = notes };
        }
        var left = IdleStick(s.Select(p => (double)p.LX).ToList(), s.Select(p => (double)p.LY).ToList());
        var right = IdleStick(s.Select(p => (double)p.RX).ToList(), s.Select(p => (double)p.RY).ToList());
        int trig = s.Max(p => Math.Max(p.LeftTrigger, p.RightTrigger));
        int ghost = 0;
        for (int i = 1; i < s.Count; i++) ghost += System.Numerics.BitOperations.PopCount((uint)(s[i].Buttons & ~s[i - 1].Buttons));

        foreach (var (name, st) in new[] { ("L", left), ("R", right) })
        {
            double off = st.OffsetPct;
            notes.Add(off < 3 ? Note.Of(NoteLevel.Good, "pad.idle.center", name, Math.Round(off, 1))
                : off < 8 ? Note.Of(NoteLevel.Warning, "pad.idle.offset", name, Math.Round(off, 1))
                : Note.Of(NoteLevel.Problem, "pad.idle.drift", name, Math.Round(off, 1)));
            if (st.NoisePct > 1) notes.Add(Note.Of(NoteLevel.Warning, "pad.idle.noise", name, Math.Round(st.NoisePct, 2)));
            // Exactly 0 with no noise over the whole run: a driver or Steam Input deadzone is cutting the centre, so
            // drift smaller than that deadzone cannot be seen here.
            if (st.MaxPct == 0) notes.Add(Note.Of(NoteLevel.Info, "pad.idle.deadzone", name));
        }
        if (trig > 10) notes.Add(Note.Of(NoteLevel.Warning, "pad.idle.trigger", trig));
        if (ghost > 0) notes.Add(Note.Of(NoteLevel.Problem, "pad.idle.ghost", ghost));
        notes.Add(Note.Of(NoteLevel.Info, "pad.provisional"));
        return new IdleResult { Left = left, Right = right, MaxTriggerAtRest = trig, GhostPresses = ghost, Samples = s.Count, Notes = notes };
    }

    private static StickIdle IdleStick(List<double> x, List<double> y)
    {
        double mx = x.Average(), my = y.Average();
        double noise = Math.Sqrt((Stats.StdDev(x) * Stats.StdDev(x) + Stats.StdDev(y) * Stats.StdDev(y)) / 2);
        double max = 0;
        for (int i = 0; i < x.Count; i++) max = Math.Max(max, Math.Sqrt(x[i] * x[i] + y[i] * y[i]));
        return new StickIdle { OffsetXPct = mx / Full * 100, OffsetYPct = my / Full * 100, NoisePct = noise / Full * 100, MaxPct = max / Full * 100 };
    }

    public static RangeResult Range(IReadOnlyList<PadState> s)
    {
        var left = RangeStick(s.Select(p => ((double)p.LX, (double)p.LY)));
        var right = RangeStick(s.Select(p => ((double)p.RX, (double)p.RY)));
        var notes = new List<Note>();
        foreach (var (name, st) in new[] { ("L", left), ("R", right) })
        {
            if (st.CoveragePct < 80) { notes.Add(Note.Of(NoteLevel.Warning, "pad.range.coverage", name, Math.Round(st.CoveragePct))); continue; }
            notes.Add(st.OuterPct >= 95 ? Note.Of(NoteLevel.Good, "pad.range.full", name, Math.Round(st.OuterPct))
                : Note.Of(NoteLevel.Warning, "pad.range.short", name, Math.Round(st.OuterPct)));
            if (st.SquareOutput) { notes.Add(Note.Of(NoteLevel.Info, "pad.range.square", name, Math.Round(st.CircularityErrPct, 1))); continue; }
            notes.Add(st.CircularityErrPct < 6 ? Note.Of(NoteLevel.Good, "pad.range.round", name, Math.Round(st.CircularityErrPct, 1))
                : st.CircularityErrPct < 12 ? Note.Of(NoteLevel.Warning, "pad.range.uneven", name, Math.Round(st.CircularityErrPct, 1))
                : Note.Of(NoteLevel.Info, "pad.range.square", name, Math.Round(st.CircularityErrPct, 1)));
        }
        int lt = s.Count > 0 ? s.Max(p => p.LeftTrigger) : 0, rt = s.Count > 0 ? s.Max(p => p.RightTrigger) : 0;
        int lSteps = s.Select(p => p.LeftTrigger).Distinct().Count(), rSteps = s.Select(p => p.RightTrigger).Distinct().Count();
        if (lt > 0 || rt > 0)
        {
            notes.Add(lt >= 250 && rt >= 250 ? Note.Of(NoteLevel.Good, "pad.trig.full", lt, rt) : Note.Of(NoteLevel.Warning, "pad.trig.short", lt, rt));
        }
        var lProfile = TriggerProfile(s.Select(p => p.LeftTrigger));
        var rProfile = TriggerProfile(s.Select(p => p.RightTrigger));
        foreach (var (name, pr) in new[] { ("LT", lProfile), ("RT", rProfile) })
        {
            if (pr.TooFast) { notes.Add(Note.Of(NoteLevel.Info, "pad.trig.fast", name)); continue; }
            if (pr.StartJump) notes.Add(Note.Of(NoteLevel.Info, "pad.trig.start", name, pr.First, Math.Round(pr.First / 2.55)));
            if (pr.EndJump) notes.Add(Note.Of(NoteLevel.Info, "pad.trig.end", name, 255 - pr.TopJump, Math.Round(pr.TopJump / 2.55)));
        }
        notes.Add(Note.Of(NoteLevel.Info, "pad.provisional"));
        return new RangeResult
        {
            Left = left, Right = right, LeftTriggerMax = lt, RightTriggerMax = rt, LeftTriggerSteps = lSteps, RightTriggerSteps = rSteps,
            LeftTriggerFirst = lProfile.First, RightTriggerFirst = rProfile.First,
            LeftTriggerTopJump = lProfile.TopJump, RightTriggerTopJump = rProfile.TopJump, Notes = notes,
        };
    }

    /// <summary>
    /// The values a trigger gave on a slow pull. A deadzone shows as a jump at an end: from 0 straight to a high first
    /// value, or from a value well short of 255 straight to 255. A jump only counts when it is much bigger than the
    /// trigger's ordinary step, so a coarse trigger (few steps) is not mistaken for one with a deadzone; a pull too
    /// fast to have caught the steps (fewer than 16 distinct values) is not judged.
    /// </summary>
    public static (int First, int TopJump, bool StartJump, bool EndJump, bool TooFast) TriggerProfile(IEnumerable<byte> values)
    {
        var v = values.Select(x => (int)x).Where(x => x > 0).Distinct().OrderBy(x => x).ToList();
        if (v.Count == 0) return (0, 0, false, false, false);
        int first = v[0];
        int top = v[^1] == 255 && v.Count > 1 ? 255 - v[^2] : 0;
        if (v.Count < 16) return (first, top, false, false, true);
        var gaps = new List<double>();
        for (int i = 1; i < v.Count; i++) gaps.Add(v[i] - v[i - 1]);
        double typical = Stats.Median(gaps);
        double limit = Math.Max(12, 4 * typical);
        return (first, top, first > limit, top > limit, false);
    }

    public static StickRange RangeStick(IEnumerable<(double X, double Y)> points)
    {
        int bins = StickRange.RangeAnalyzerBins;
        var maxR = new double[bins];
        foreach (var (x, y) in points)
        {
            double r = Math.Sqrt(x * x + y * y) / Full;
            if (r < 0.5) continue; // only the edge counts
            double a = Math.Atan2(y, x);
            int b = (int)Math.Floor((a + Math.PI) / (2 * Math.PI) * bins) % bins;
            maxR[b] = Math.Max(maxR[b], r);
        }
        var visited = maxR.Where(r => r > 0).ToList();
        if (visited.Count == 0) return new StickRange { BinRadius = maxR };
        double outer = Stats.Median(visited);
        double err = visited.Average(r => Math.Abs(r / outer - 1)) * 100;

        // Fit a square too: at angle θ from the nearest axis its edge is 1/cos θ times the axis radius. A square gate
        // gives ~10 % out-of-round against a circle, which is the shape, not wear; tell the two apart by which fits.
        var square = new List<(double R, double Model)>();
        for (int b = 0; b < bins; b++)
        {
            if (maxR[b] <= 0) continue;
            double center = -Math.PI + (b + 0.5) * 2 * Math.PI / bins;
            double fromAxis = Math.Abs(Math.IEEERemainder(center, Math.PI / 2));
            square.Add((maxR[b], 1 / Math.Cos(fromAxis)));
        }
        double side = Stats.Median(square.Select(p => p.R / p.Model));
        double squareErr = square.Average(p => Math.Abs(p.R / (side * p.Model) - 1)) * 100;
        bool isSquare = visited.Count >= bins * 0.8 && squareErr < 5 && squareErr < err / 2;
        return new StickRange
        {
            OuterPct = Math.Min(isSquare ? side : outer, 1.0) * 100, CircularityErrPct = err, SquareOutput = isSquare,
            CoveragePct = 100.0 * visited.Count / bins, BinRadius = maxR,
        };
    }
}
