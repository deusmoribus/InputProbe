using InputProbe.Core.Analysis;

namespace InputProbe.Core.History;

public enum Better { None, Higher, Lower, CloserToZero }

/// <summary>One headline number of a run, named as in the interface (English), with which direction is better.</summary>
public sealed record Metric(string Name, double Value, string Unit, Better Better, string Format = "0.##");

/// <summary>Turns any analysis result into the few numbers worth keeping and comparing.</summary>
public static class Summary
{
    public static List<Metric> For(object result) => result switch
    {
        DeliveryResult d => Delivery(d),
        DpiResult d => new()
        {
            new("True DPI", d.MeasuredCpi, "", Better.None, "0"),
            new("Spread", d.SpreadPct, "%", Better.Lower, "0.0"),
            new("Deviation", d.DeviationFromClaimedPct ?? double.NaN, "%", Better.CloserToZero, "+0.0;-0.0;0"),
            new("Passes", d.Strokes.Count(s => !s.Excluded), "", Better.None, "0"),
        },
        AccelResult a => new()
        {
            new("Acceleration", a.ChangePct, "%", Better.CloserToZero, "+0.0;-0.0;0"),
            new("Slow speed", a.SlowSpeedMs, "m/s", Better.None, "0.00"),
            new("Fast speed", a.FastSpeedMs, "m/s", Better.None, "0.00"),
            new("Passes", a.Strokes.Count(s => !s.Excluded), "", Better.None, "0"),
        },
        WakeResult w => new()
        {
            new("Rest before", w.IdleBeforeS, "s", Better.None, "0.0"),
            new("Report rate", w.NominalHz, "Hz", Better.None, "0"),
            new("Settle time", w.SettleMs, "ms", Better.Lower, "0.0"),
            new("First interval", w.FirstIntervalMs, "ms", Better.Lower, "0.00"),
            new("First 100 ms", w.ExpectedFirst100Ms > 0 ? Math.Min(100, 100.0 * w.ReportsFirst100Ms / w.ExpectedFirst100Ms) : double.NaN, "%", Better.Higher, "0"),
            new("Batched in first 100 ms", w.BatchedFirst100Ms, "", Better.Lower, "0"),
        },
        TrackingResult t => new()
        {
            new("Peak speed", t.PeakSpeedMs > 0 ? t.PeakSpeedMs : double.NaN, "m/s", Better.None, "0.00"),
            new("Straightness", t.MedianStraightnessPct, "%", Better.None, "0.00"),
            new("Tracking losses", t.Glitches, "", Better.Lower, "0"),
            new("Cross-axis flips", t.CrossFlipPct, "%", Better.Lower, "0"),
        },
        KeyboardResult k => new()
        {
            new("Presses", k.Switches.TotalPresses, "", Better.None, "0"),
            new("Chatter", k.Switches.Switches.Sum(s => s.Chatter), "", Better.Lower, "0"),
            new("Short presses", k.Switches.Switches.Sum(s => s.ShortPresses), "", Better.Lower, "0"),
            new("Rollover", k.Switches.MaxSimultaneous, "", Better.Higher, "0"),
            new("Polling rate (estimate)", k.EstimatedHz ?? double.NaN, "Hz", Better.None, "0"),
        },
        SwitchResult s => new()
        {
            new("Presses", s.TotalPresses, "", Better.None, "0"),
            new("Chatter", s.Switches.Sum(x => x.Chatter), "", Better.Lower, "0"),
            new("Short presses", s.Switches.Sum(x => x.ShortPresses), "", Better.Lower, "0"),
            new("Max CPS", s.MaxPerSecond, "", Better.None, "0"),
            new("Min gap", s.Switches.Select(x => x.MinReleaseToPressMs).Where(v => !double.IsNaN(v)).DefaultIfEmpty(double.NaN).Min(), "ms", Better.Higher, "0.0"),
            new("Wheel notches", s.Wheel is { Events: > 0 } w ? w.Notches : double.NaN, "", Better.None, "0"),
            new("Wheel reversals", s.Wheel is { Events: > 0 } w2 ? w2.Reversals : double.NaN, "", Better.Lower, "0"),
        },
        IdleResult i => new()
        {
            new("Left offset", i.Left.OffsetPct, "%", Better.Lower, "0.0"),
            new("Right offset", i.Right.OffsetPct, "%", Better.Lower, "0.0"),
            new("Left noise", i.Left.NoisePct, "%", Better.Lower, "0.00"),
            new("Right noise", i.Right.NoisePct, "%", Better.Lower, "0.00"),
            new("Ghost presses", i.GhostPresses, "", Better.Lower, "0"),
        },
        RangeResult r => new()
        {
            new("Left outer range", r.Left.OuterPct, "%", Better.Higher, "0"),
            new("Right outer range", r.Right.OuterPct, "%", Better.Higher, "0"),
            new("Left out-of-round", r.Left.CircularityErrPct, "%", Better.Lower, "0.0"),
            new("Right out-of-round", r.Right.CircularityErrPct, "%", Better.Lower, "0.0"),
            new("Left trigger", r.LeftTriggerMax, "/255", Better.Higher, "0"),
            new("Right trigger", r.RightTriggerMax, "/255", Better.Higher, "0"),
            new("Left trigger steps", r.LeftTriggerSteps, "", Better.Higher, "0"),
            new("Right trigger steps", r.RightTriggerSteps, "", Better.Higher, "0"),
        },
        _ => new(),
    };

    private static List<Metric> Delivery(DeliveryResult d) => new()
    {
        new("Delivery score", d.Score, "/10", Better.Higher, "0.0"),
        new("Report rate", d.NominalHz, "Hz", Better.None, "0"),
        new("Average rate", d.AverageHz, "Hz", Better.None, "0.0"),
        new("Delivered slots", d.DeliveredPct, "%", Better.Higher, "0.00"),
        new("Median interval", d.MedianUs, "µs", Better.None, "0.0"),
        new("IQR", d.IqrUs, "µs", Better.Lower, "0.0"),
        new("p99", d.P99Us, "µs", Better.Lower, "0.0"),
        new("p99.9", d.P999Us, "µs", Better.Lower, "0.0"),
        new("Missed slots", d.MissedSlots, "", Better.Lower, "0"),
        new("Batched", d.BatchedPct, "%", Better.Lower, "0.00"),
        new("Longest gap", d.LongestGapUs / 1000, "ms", Better.Lower, "0.00"),
        new("Score spread", d.RepeatScores.Length > 1 ? d.RepeatScores.Max() - d.RepeatScores.Min() : double.NaN, "", Better.Lower, "0.0"),
        new("PC pauses", d.HostChecked ? d.HostStalls : double.NaN, "", Better.Lower, "0"),
    };

    /// <summary>Which of two values is better for this metric: +1 if b is better, −1 if worse, 0 if equal or not rated.</summary>
    public static int Compare(Better better, double a, double b)
    {
        if (double.IsNaN(a) || double.IsNaN(b) || better == Better.None) return 0;
        double eps = Math.Max(1e-9, Math.Max(Math.Abs(a), Math.Abs(b)) * 0.005); // ignore differences under 0.5 %
        double da = better == Better.CloserToZero ? Math.Abs(a) : a;
        double db = better == Better.CloserToZero ? Math.Abs(b) : b;
        if (Math.Abs(da - db) <= eps) return 0;
        bool bHigher = db > da;
        return better == Better.Higher ? (bHigher ? 1 : -1) : (bHigher ? -1 : 1);
    }
}
