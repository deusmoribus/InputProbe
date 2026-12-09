namespace InputProbe.Core.Analysis;

/// <summary>One report of one device: host timestamp, whether it was drained together with an earlier one, and
/// how many counts of motion it carried (or -1 when motion does not apply, e.g. a controller).</summary>
public readonly record struct TimedReport(long Ticks, bool Batched, int Motion = -1);

public enum DeliveryStatus { Ok, Limited, Invalid }

/// <summary>Late: a slot was lost. Delayed: the interval was long, but the next report(s) came sooner and made up
/// for it, so nothing was lost; the host just delivered one report late.</summary>
public enum IntervalClass : byte { OnTime, Batched, Late, SlowGap, Delayed }

public sealed class DeliveryResult
{
    public DeliveryStatus Status { get; init; }
    public string? StatusKey { get; init; }
    public int Reports { get; init; }
    public double DurationS { get; init; }
    public double AverageHz { get; init; }
    public int NominalHz { get; init; }
    public bool NominalFromUser { get; init; }
    public bool NominalStandard { get; init; }
    public double PeriodUs { get; init; }
    public double MedianUs { get; init; }
    public double IqrUs { get; init; }
    public double P01Us { get; init; }
    public double P99Us { get; init; }
    public double P999Us { get; init; }
    public double MaxUs { get; init; }
    public double BatchedPct { get; init; }
    public int Gaps { get; init; }
    /// <summary>Long intervals made up by the reports right after them: delivered late, nothing lost.</summary>
    public int Delayed { get; init; }
    public int SlowGaps { get; init; }
    public long MissedSlots { get; init; }
    public double DeliveredPct { get; init; }
    public double SlowSharePct { get; init; }
    public double LongestGapUs { get; init; }
    public double LongestGapAtS { get; init; }
    public double Score { get; init; }
    public List<Note> Notes { get; init; } = new();

    /// <summary>Intervals by length in periods: 60 bins of 0.05 T from 0 to 3 T and one for 3 T and more; batched
    /// reports left out. Small enough to keep in History, so two saved runs can be compared as histograms.</summary>
    public int[] Histogram { get; init; } = Array.Empty<int>();

    /// <summary>Scores of every part when the run was repeated (DeliveryRepeat), else empty.</summary>
    public double[] RepeatScores { get; set; } = Array.Empty<double>();

    // PC pauses during the run (HostProbe), filled in by HostLoad.Apply when the probe ran.
    public bool HostChecked { get; set; }
    public int HostStalls { get; set; }
    public double HostLongestStallMs { get; set; }
    /// <summary>Gaps and delayed reports, and how many of them fell into a PC pause.</summary>
    public int HostGapsChecked { get; set; }
    public int HostGapsInStalls { get; set; }

    /// <summary>For charts: time since start (s), interval (µs), class. Batched reports have interval 0.</summary>
    public double[] TimeS { get; init; } = Array.Empty<double>();
    public double[] IntervalUs { get; init; } = Array.Empty<double>();
    public IntervalClass[] Classes { get; init; } = Array.Empty<IntervalClass>();
}

/// <summary>
/// How evenly reports reached the host. The score (1–10) measures steadiness at the detected rate; the rate itself
/// is reported separately, so a steady 1000 Hz device and a steady 8000 Hz device can both score 10.
/// </summary>
public static class DeliveryAnalyzer
{
    public const int MinIntervals = 200;
    public const double MinDurationS = 2.0;

    public static DeliveryResult Analyze(IReadOnlyList<TimedReport> reports, long tickFrequency, int userHz = 0, bool motionAware = true)
    {
        Guard.Frequency(tickFrequency);
        ArgumentOutOfRangeException.ThrowIfNegative(userHz);
        reports = Guard.InTimeOrder(reports, r => r.Ticks);
        int n = reports.Count;
        if (n < 3)
            return new DeliveryResult { Status = DeliveryStatus.Invalid, StatusKey = "delivery.invalid.none", Reports = n, Score = 0 };

        double usPerTick = 1e6 / tickFrequency;
        double t0 = reports[0].Ticks;
        double durationS = (reports[n - 1].Ticks - t0) * usPerTick / 1e6;

        var time = new double[n];
        var dt = new double[n];
        var cls = new IntervalClass[n];
        var valid = new List<double>(n);
        int batched = 0;
        for (int i = 0; i < n; i++)
        {
            time[i] = (reports[i].Ticks - t0) * usPerTick / 1e6;
            if (i == 0) continue;
            dt[i] = (reports[i].Ticks - reports[i - 1].Ticks) * usPerTick;
            if (reports[i].Batched) { batched++; cls[i] = IntervalClass.Batched; dt[i] = 0; }
            else valid.Add(dt[i]);
        }

        var sorted = valid.OrderBy(v => v).ToList();
        double median = Stats.Percentile(sorted, 50);
        double p30 = Stats.Percentile(sorted, 30);
        // All reports batched, or most of them sharing one timestamp: there is no interval to measure a rate from.
        if (!(median > 0))
            return new DeliveryResult { Status = DeliveryStatus.Invalid, StatusKey = "delivery.invalid.few", Reports = n, DurationS = durationS, Score = 0 };

        // Nominal period: what the user set, otherwise the standard rate nearest to the lower part of the distribution
        // (gaps from slow movement only ever lengthen intervals, so the lower percentiles are the device's own slot).
        int nominal;
        bool standard = true;
        if (userHz > 0) nominal = userHz;
        else
        {
            // Host jitter can pull the lower percentiles below the slot; the median is the fallback for that case.
            var snapped = Stats.SnapRate(p30) ?? Stats.SnapRate(median);
            if (snapped.HasValue) nominal = snapped.Value;
            else { nominal = Math.Max(1, (int)Math.Round(1e6 / median)); standard = false; } // < 0.5 Hz must not become 0
        }
        double T = 1e6 / nominal;

        // Speed estimate around each report (counts per µs) for telling "nothing to send" gaps from real ones.
        long missed = 0;
        int gaps = 0, delayed = 0, slowGaps = 0, stalls = 0, slowReports = 0, motionReports = 0;
        double longest = 0, longestAt = 0;
        for (int i = 1; i < n; i++)
        {
            if (motionAware && reports[i].Motion >= 0)
            {
                motionReports++;
                if (reports[i].Motion <= 1) slowReports++;
            }
            if (cls[i] == IntervalClass.Batched) continue;
            if (dt[i] <= 1.5 * T) { cls[i] = IntervalClass.OnTime; continue; }

            bool slow = motionAware && IsSlowAround(reports, time, i, T);
            if (slow) { cls[i] = IntervalClass.SlowGap; slowGaps++; continue; }

            // A report that reached the host late is followed by one or more that come sooner (or batched, 0 µs)
            // until the timeline is back on its slots. Counting those catch-up reports tells a late delivery
            // (as many reports as slots: nothing lost) from a lost report.
            // Two ways to see the catch-up; a lost report is never made up for, so the smaller count is the right one.
            // (a) The clearly early or batched reports right after the long interval (2977 µs, then two batched).
            double span = dt[i];
            int got = 1;
            for (int k = i + 1; k < n && (cls[k] == IntervalClass.Batched || dt[k] < 0.8 * T); k++) { span += dt[k]; got++; }
            long lost = Math.Max(0, (long)Math.Round(span / T) - got);
            // (b) Following the next few reports until the timeline is back on its slots (whole periods within ±¼):
            // 1587 + 942 + 465 µs is three slots and three reports.
            span = dt[i]; got = 1;
            for (int k = i; k < n && k <= i + 4 && lost > 0; k++)
            {
                if (k > i) { span += dt[k]; got++; }
                double slots = span / T;
                if (Math.Abs(slots - Math.Round(slots)) <= 0.25) { lost = Math.Min(lost, Math.Max(0, (long)Math.Round(slots) - got)); break; }
            }
            if (lost > 0) { cls[i] = IntervalClass.Late; gaps++; missed += lost; }
            else { cls[i] = IntervalClass.Delayed; delayed++; }
            if (dt[i] > Math.Max(8 * T, 4000)) stalls++;
            if (dt[i] > longest) { longest = dt[i]; longestAt = time[i]; }
        }

        // Slots the device should have filled = covered time minus slow-movement gaps, in periods.
        double slowTimeUs = 0;
        for (int i = 1; i < n; i++) if (cls[i] == IntervalClass.SlowGap) slowTimeUs += dt[i];
        double expectedSlots = Math.Max(1, (durationS * 1e6 - slowTimeUs) / T);
        double missedRatio = Math.Clamp(missed / expectedSlots, 0, 1);
        double deliveredPct = 100 * (1 - missedRatio);
        double batchedPct = 100.0 * batched / Math.Max(1, n - 1);
        double slowShare = motionReports == 0 ? 0 : 100.0 * slowReports / motionReports;

        double iqr = Stats.Percentile(sorted, 75) - Stats.Percentile(sorted, 25);
        double p99 = Stats.Percentile(sorted, 99);

        var notes = new List<Note>();
        double penalty = 0;
        void Cost(double pts, string key, params object[] args)
        {
            pts = Math.Round(pts, 1);
            if (pts <= 0) return;
            penalty += pts;
            notes.Add(Note.Cost(pts, key, args));
        }

        Cost(Math.Min(4.5, 150 * missedRatio), "delivery.cost.missed", Math.Round(missedRatio * 100, 2), missed);
        if (p99 / T > 1.5) Cost(Math.Min(2.0, (p99 / T - 1.5) * 1.0), "delivery.cost.tail", Math.Round(p99, 0), Math.Round(p99 / T, 1));
        if (iqr / T > 0.25) Cost(Math.Min(1.5, (iqr / T - 0.25) * 3), "delivery.cost.jitter", Math.Round(iqr, 1), Math.Round(100 * iqr / T, 0));
        if (batchedPct > 5) Cost(Math.Min(2.0, (batchedPct - 5) / 10), "delivery.cost.batched", Math.Round(batchedPct, 1));
        if (stalls > 0) Cost(Math.Min(2.0, 0.5 * stalls), "delivery.cost.stalls", stalls, Math.Round(longest / 1000, 2));

        double score = Math.Round(Math.Clamp(10 - penalty, 1, 10), 1);

        var status = DeliveryStatus.Ok;
        string? statusKey = null;
        if (valid.Count < MinIntervals || durationS < MinDurationS)
        {
            status = DeliveryStatus.Invalid;
            statusKey = "delivery.invalid.few";
        }
        else if (motionAware && slowShare > 50)
        {
            status = DeliveryStatus.Limited;
            statusKey = "delivery.limited.slow";
        }

        if (!standard) notes.Add(Note.Of(NoteLevel.Info, "delivery.info.nonstandard", nominal));
        if (userHz > 0 && (Stats.SnapRate(p30) ?? Stats.SnapRate(median)) is int detected && detected != userHz)
            notes.Add(Note.Of(NoteLevel.Warning, "delivery.warn.userhz", userHz, detected));
        if (slowGaps > 0) notes.Add(Note.Of(NoteLevel.Info, "delivery.info.slowgaps", slowGaps));
        if (delayed > 0) notes.Add(Note.Of(NoteLevel.Info, "delivery.info.delayed", delayed));
        if (penalty == 0 && status == DeliveryStatus.Ok)
        {
            // "Clean" only when it really was; otherwise say what was seen and that it is too small to score.
            if (gaps == 0 && batched == 0) notes.Add(Note.Of(NoteLevel.Good, "delivery.good.clean"));
            else notes.Add(Note.Of(NoteLevel.Good, "delivery.good.minor", gaps, missed, batched, Math.Round(longest / 1000, 2)));
        }

        return new DeliveryResult
        {
            Status = status, StatusKey = statusKey, Reports = n, DurationS = durationS,
            AverageHz = durationS > 0 ? (n - 1) / durationS : 0,
            NominalHz = nominal, NominalFromUser = userHz > 0, NominalStandard = standard, PeriodUs = T,
            MedianUs = median, IqrUs = iqr, P01Us = Stats.Percentile(sorted, 1), P99Us = p99,
            P999Us = Stats.Percentile(sorted, 99.9), MaxUs = sorted.Count > 0 ? sorted[^1] : 0,
            BatchedPct = batchedPct, Gaps = gaps, Delayed = delayed, SlowGaps = slowGaps, MissedSlots = missed, DeliveredPct = deliveredPct,
            SlowSharePct = slowShare, LongestGapUs = longest, LongestGapAtS = longestAt,
            Score = status == DeliveryStatus.Invalid ? 0 : score, Notes = notes,
            TimeS = time, IntervalUs = dt, Classes = cls, Histogram = HistogramOf(dt, cls, T),
        };
    }

    public const int HistogramBins = 60;
    public const double HistogramBinWidth = 0.05; // periods

    public static int[] HistogramOf(double[] intervalUs, IntervalClass[] classes, double periodUs)
    {
        var c = new int[HistogramBins + 1];
        if (!(periodUs > 0)) return c;
        for (int i = 1; i < intervalUs.Length; i++)
        {
            if (classes[i] == IntervalClass.Batched) continue;
            int b = (int)Math.Floor(intervalUs[i] / periodUs / HistogramBinWidth);
            c[Math.Clamp(b, 0, HistogramBins)]++;
        }
        return c;
    }

    /// <summary>
    /// A gap is "nothing to send" when the hand moved so slowly around it that less than one count accumulated per
    /// slot. Speed comes from the reports within ±5 ms of the gap, with the gap itself left out of the time base.
    /// </summary>
    private static bool IsSlowAround(IReadOnlyList<TimedReport> r, double[] timeS, int gapEnd, double T)
    {
        double start = timeS[gapEnd - 1], end = timeS[gapEnd];
        const double window = 0.005;
        double counts = 0, span = 0;
        int lo = gapEnd - 1;
        while (lo > 0 && start - timeS[lo - 1] <= window) lo--;
        int hi = gapEnd;
        while (hi + 1 < r.Count && timeS[hi + 1] - end <= window) hi++;
        for (int k = lo; k <= hi; k++) counts += Math.Max(0, r[k].Motion);
        span = (start - timeS[lo]) + (timeS[hi] - end);
        if (span <= 0 || hi - lo < 2) return true; // isolated report: the hand was barely moving
        double countsPerSlot = counts / (span * 1e6) * T;
        return countsPerSlot < 1.0;
    }
}
