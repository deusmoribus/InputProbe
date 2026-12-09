namespace InputProbe.Core.Analysis;

public sealed class WakeResult
{
    public double IdleBeforeS { get; init; }
    public int NominalHz { get; init; }
    public double FirstIntervalMs { get; init; }
    public int ReportsFirst100Ms { get; init; }
    public double ExpectedFirst100Ms { get; init; }
    public int BatchedFirst100Ms { get; init; }
    /// <summary>From the first report until intervals stay on the steady rate; NaN if they never did.</summary>
    public double SettleMs { get; init; }
    public List<Note> Notes { get; init; } = new();
}

/// <summary>
/// How a mouse resumes after resting: whether its first reports come in bunches or slowly, and how long until they
/// arrive at the steady rate. The PC only sees reports, so the time from the hand's movement to the first report
/// (the wake-up latency itself) cannot be measured here; the result says so.
/// </summary>
public static class WakeAnalyzer
{
    public const int MinReports = 30;
    public const int SettleRun = 10;

    public static WakeResult Analyze(IReadOnlyList<TimedReport> reports, long freq, double idleBeforeS)
    {
        Guard.Frequency(freq);
        var r = Guard.InTimeOrder(reports, x => x.Ticks);
        var notes = new List<Note>();
        if (r.Count < MinReports)
        {
            notes.Add(Note.Of(NoteLevel.Warning, "wake.few"));
            return new WakeResult { IdleBeforeS = idleBeforeS, SettleMs = double.NaN, FirstIntervalMs = double.NaN, Notes = notes };
        }
        double Ms(int i) => (r[i].Ticks - r[0].Ticks) * 1000.0 / freq;
        double Us(int i) => (r[i].Ticks - r[i - 1].Ticks) * 1e6 / freq;

        // Steady period: reports from 200 ms on, when any wake-up behaviour is over; the whole run if it is short.
        var steady = Enumerable.Range(1, r.Count - 1).Where(i => !r[i].Batched && Ms(i) >= 200).Select(Us).OrderBy(v => v).ToList();
        if (steady.Count < 20) steady = Enumerable.Range(1, r.Count - 1).Where(i => !r[i].Batched).Select(Us).OrderBy(v => v).ToList();
        double median = Stats.Percentile(steady, 50);
        if (!(median > 0))
        {
            // Every report after the first arrived batched: there is no interval to find a rate from.
            notes.Add(Note.Of(NoteLevel.Warning, "wake.unsettled"));
            notes.Add(Note.Of(NoteLevel.Info, "wake.limit"));
            return new WakeResult { IdleBeforeS = idleBeforeS, SettleMs = double.NaN, FirstIntervalMs = double.NaN, Notes = notes };
        }
        int hz = Stats.SnapRate(median) ?? Math.Max(1, (int)Math.Round(1e6 / median)); // as in Delivery: below 0.5 Hz is 1, not 0
        double T = hz > 0 ? 1e6 / hz : median;

        int first100 = 0, batched100 = 0;
        for (int i = 0; i < r.Count && Ms(i) < 100; i++) { first100++; if (r[i].Batched) batched100++; }

        // Settled: from this report on, SettleRun intervals in a row are on time and none batched.
        double settle = double.NaN;
        for (int k = 0; k + SettleRun < r.Count; k++)
        {
            bool ok = true;
            for (int i = k + 1; i <= k + SettleRun && ok; i++) ok = !r[i].Batched && Us(i) <= 1.5 * T;
            if (ok) { settle = Ms(k); break; }
        }

        if (double.IsNaN(settle)) notes.Add(Note.Of(NoteLevel.Warning, "wake.unsettled"));
        else if (settle <= 25) notes.Add(Note.Of(NoteLevel.Good, "wake.settle.fast", Math.Round(settle, 1)));
        else notes.Add(Note.Of(NoteLevel.Warning, "wake.settle.slow", Math.Round(settle, 1)));
        if (batched100 > 0) notes.Add(Note.Of(NoteLevel.Info, "wake.batched", batched100));
        notes.Add(Note.Of(NoteLevel.Info, "wake.limit"));

        return new WakeResult
        {
            IdleBeforeS = idleBeforeS, NominalHz = hz,
            FirstIntervalMs = r[1].Batched ? 0 : Us(1) / 1000,
            ReportsFirst100Ms = first100, ExpectedFirst100Ms = T > 0 ? 100_000 / T : 0, BatchedFirst100Ms = batched100,
            SettleMs = settle, Notes = notes,
        };
    }
}
