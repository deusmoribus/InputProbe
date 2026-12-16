namespace InputProbe.Core.Analysis;

/// <summary>
/// One run is a hint; repeated runs show whether the result holds. A long recording is cut into equal parts, each
/// analysed on its own; the part with the median score is the result shown, and the note gives every part's score and
/// the spread. Parts that are too short to judge are left out; with fewer than two good parts there is no repeat.
/// </summary>
public static class DeliveryRepeat
{
    /// <returns>The median part, with <see cref="DeliveryResult.RepeatScores"/> set, and the first report's timestamp
    /// of that part; or null when fewer than two parts could be judged.</returns>
    public static (DeliveryResult Result, long FirstTicks)? Analyze(IReadOnlyList<TimedReport> reports, long freq, int parts, int userHz = 0, bool motionAware = true)
    {
        Guard.Frequency(freq);
        if (parts < 2 || reports.Count < 3) return null;
        reports = Guard.InTimeOrder(reports, r => r.Ticks);
        long t0 = reports[0].Ticks, span = reports[^1].Ticks - t0;
        var done = new List<(DeliveryResult R, long First)>();
        for (int p = 0; p < parts; p++)
        {
            long a = t0 + span * p / parts, b = t0 + span * (p + 1) / parts;
            var part = reports.Where(r => r.Ticks >= a && (p == parts - 1 ? r.Ticks <= b : r.Ticks < b)).ToList();
            if (part.Count < 3) continue;
            var res = DeliveryAnalyzer.Analyze(part, freq, userHz, motionAware);
            if (res.Status != DeliveryStatus.Invalid) done.Add((res, part[0].Ticks));
        }
        if (done.Count < 2) return null;
        var scores = done.Select(d => d.R.Score).ToArray();
        var median = done.OrderBy(d => d.R.Score).ElementAt(done.Count / 2);
        median.R.RepeatScores = scores;
        double spread = scores.Max() - scores.Min();
        median.R.Notes.Insert(0, Note.Of(spread <= 0.5 ? NoteLevel.Good : NoteLevel.Warning, spread <= 0.5 ? "delivery.repeat.steady" : "delivery.repeat.varies",
            // Invariant, not the interface or Windows format: the text is stored in the result and travels with saved
            // files, where a decimal comma would show the PC's locale.
            string.Join(" · ", scores.Select(s => s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))), Math.Round(spread, 1), done.Count));
        return (median.R, median.First);
    }
}
