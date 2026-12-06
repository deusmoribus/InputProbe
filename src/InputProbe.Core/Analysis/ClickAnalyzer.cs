namespace InputProbe.Core.Analysis;

/// <summary>A press or release of one switch (mouse button index or key id) at a host timestamp.</summary>
public readonly record struct SwitchEvent(long Ticks, int Id, bool Down);

public sealed class SwitchStats
{
    public int Id { get; init; }
    public int Presses { get; init; }
    public double MedianHoldMs { get; init; }
    public double MinHoldMs { get; init; }
    public double MinReleaseToPressMs { get; init; }
    public int Chatter { get; init; }       // release → press faster than the threshold
    public int ShortPresses { get; init; }  // press shorter than ShortPressMs
    public int Repeats { get; init; }       // down while already down (keyboard auto-repeat)
    public List<double> ChatterAtS { get; init; } = new();
}

public sealed class SwitchResult
{
    public List<SwitchStats> Switches { get; init; } = new();
    public int TotalPresses { get; init; }
    public double MaxPerSecond { get; init; }
    public int MaxSimultaneous { get; init; }
    public double ChatterThresholdMs { get; init; }
    public List<Note> Notes { get; init; } = new();
    /// <summary>The scroll wheel of the same run (Clicks test), or null when it was not turned.</summary>
    public WheelResult? Wheel { get; set; }
}

/// <summary>
/// Double-click / chatter detection for mouse buttons and keys. A worn switch bounces: Windows sees release and
/// press again within a few milliseconds although the finger pressed once.
/// </summary>
public static class SwitchAnalyzer
{
    public const double DefaultChatterMs = 30;
    public const double ShortPressMs = 4;

    public static SwitchResult Analyze(IReadOnlyList<SwitchEvent> events, long freq, double chatterMs = DefaultChatterMs, string notePrefix = "click")
    {
        Guard.Frequency(freq);
        Guard.NonNegative(chatterMs, nameof(chatterMs));
        events = Guard.InTimeOrder(events, e => e.Ticks);
        double ms(long ticks) => ticks * 1000.0 / freq;
        var byId = new Dictionary<int, List<SwitchEvent>>();
        foreach (var e in events) { if (!byId.TryGetValue(e.Id, out var l)) byId[e.Id] = l = new(); l.Add(e); }

        long t0 = events.Count > 0 ? events[0].Ticks : 0;
        var stats = new List<SwitchStats>();
        var pressTimes = new List<long>();
        foreach (var (id, list) in byId.OrderBy(k => k.Key))
        {
            bool down = false;
            long downAt = 0, lastUp = long.MinValue;
            var holds = new List<double>();
            double minGap = double.PositiveInfinity;
            int chatter = 0, shortP = 0, repeats = 0;
            var chatterAt = new List<double>();
            foreach (var e in list)
            {
                if (e.Down)
                {
                    if (down) { repeats++; continue; }
                    down = true; downAt = e.Ticks;
                    pressTimes.Add(e.Ticks);
                    if (lastUp != long.MinValue)
                    {
                        double gap = ms(e.Ticks - lastUp);
                        minGap = Math.Min(minGap, gap);
                        if (gap < chatterMs) { chatter++; chatterAt.Add(ms(e.Ticks - t0) / 1000); }
                    }
                }
                else
                {
                    if (!down) continue;
                    down = false; lastUp = e.Ticks;
                    double hold = ms(e.Ticks - downAt);
                    holds.Add(hold);
                    if (hold < ShortPressMs) shortP++;
                }
            }
            stats.Add(new SwitchStats
            {
                Id = id, Presses = holds.Count + (down ? 1 : 0),
                MedianHoldMs = holds.Count > 0 ? Stats.Median(holds) : double.NaN,
                MinHoldMs = holds.Count > 0 ? holds.Min() : double.NaN,
                MinReleaseToPressMs = double.IsPositiveInfinity(minGap) ? double.NaN : minGap,
                Chatter = chatter, ShortPresses = shortP, Repeats = repeats, ChatterAtS = chatterAt,
            });
        }

        // Highest presses per second over a sliding one-second window.
        pressTimes.Sort();
        double maxRate = 0;
        for (int i = 0, j = 0; i < pressTimes.Count; i++)
        {
            while (pressTimes[i] - pressTimes[j] > freq) j++;
            maxRate = Math.Max(maxRate, i - j + 1);
        }

        // Most switches held at once (keyboard rollover; for a mouse, chords).
        int held = 0, maxHeld = 0;
        var isDown = new HashSet<int>();
        foreach (var e in events)
        {
            if (e.Down) { if (isDown.Add(e.Id)) held++; }
            else if (isDown.Remove(e.Id)) held--;
            maxHeld = Math.Max(maxHeld, held);
        }

        var notes = new List<Note>();
        int totalChatter = stats.Sum(s => s.Chatter);
        int totalShort = stats.Sum(s => s.ShortPresses);
        int presses = stats.Sum(s => s.Presses);
        if (presses == 0) notes.Add(Note.Of(NoteLevel.Warning, notePrefix + ".none"));
        else if (totalChatter == 0 && totalShort == 0) notes.Add(Note.Of(NoteLevel.Good, notePrefix + ".clean", presses));
        if (totalChatter > 0) notes.Add(Note.Of(NoteLevel.Problem, notePrefix + ".chatter", totalChatter, chatterMs));
        if (totalShort > 0) notes.Add(Note.Of(NoteLevel.Warning, notePrefix + ".short", totalShort, ShortPressMs));

        return new SwitchResult
        {
            Switches = stats, TotalPresses = presses, MaxPerSecond = maxRate, MaxSimultaneous = maxHeld,
            ChatterThresholdMs = chatterMs, Notes = notes,
        };
    }
}
