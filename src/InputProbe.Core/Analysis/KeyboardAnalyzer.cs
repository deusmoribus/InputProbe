namespace InputProbe.Core.Analysis;

public sealed class KeyboardResult
{
    public SwitchResult Switches { get; init; } = new();
    public int? EstimatedHz { get; init; }
    public double EstimatedPeriodUs { get; init; }
    public int RateSamples { get; init; }
    public List<Note> Notes { get; init; } = new();
}

/// <summary>Key chatter, rollover and an estimate of the keyboard's report rate.</summary>
public static class KeyboardAnalyzer
{
    /// <summary>
    /// <paramref name="events"/>: key transitions with a host timestamp and whether they were drained together with
    /// an earlier transition (then they share a report or a wake-up and say nothing about the rate).
    /// </summary>
    /// <remarks>
    /// Rate estimate: when the user slams several keys, transitions that land in consecutive reports are one report
    /// period apart. The shortest frequent interval between non-batched transitions approximates that period.
    /// It is an estimate and labelled as one.
    /// </remarks>
    public static KeyboardResult Analyze(IReadOnlyList<(SwitchEvent Event, bool Batched)> events, long freq, double chatterMs = SwitchAnalyzer.DefaultChatterMs)
    {
        events = Guard.InTimeOrder(events, e => e.Event.Ticks);
        var sw = SwitchAnalyzer.Analyze(events.Select(e => e.Event).ToList(), freq, chatterMs, "key");
        var notes = new List<Note>(sw.Notes);

        var intervals = new List<double>();
        for (int i = 1; i < events.Count; i++)
        {
            if (events[i].Batched) continue;
            double us = (events[i].Event.Ticks - events[i - 1].Event.Ticks) * 1e6 / freq;
            if (us > 80 && us < 9000) intervals.Add(us);
        }
        intervals.Sort();
        int? hz = null;
        double period = 0;
        if (intervals.Count >= 15)
        {
            period = Stats.Percentile(intervals, 10);
            hz = Stats.SnapRate(period, tolerance: 0.2); // OS scheduling blurs keyboard timing more than a slot
            notes.Add(hz.HasValue ? Note.Of(NoteLevel.Info, "key.rate", hz.Value, intervals.Count)
                : Note.Of(NoteLevel.Info, "key.rate.odd", Math.Round(1e6 / period), intervals.Count));
        }
        else notes.Add(Note.Of(NoteLevel.Info, "key.rate.few"));

        // Magnetic (Hall effect) keyboards with Rapid Trigger release and press again on a tiny finger movement,
        // which looks exactly like chatter or a too-short press. Say so before anyone replaces a switch.
        if (sw.Switches.Any(s => s.Chatter > 0 || s.ShortPresses > 0)) notes.Add(Note.Of(NoteLevel.Info, "key.rapidtrigger"));
        notes.Add(sw.MaxSimultaneous >= 6 ? Note.Of(NoteLevel.Good, "key.rollover", sw.MaxSimultaneous)
            : Note.Of(NoteLevel.Info, "key.rollover.low", sw.MaxSimultaneous));

        return new KeyboardResult { Switches = sw, EstimatedHz = hz, EstimatedPeriodUs = period, RateSamples = intervals.Count, Notes = notes };
    }
}
