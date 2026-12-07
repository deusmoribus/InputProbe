namespace InputProbe.Core.Analysis;

/// <summary>One wheel report: host timestamp and the delta Windows got (120 = one notch; high-resolution wheels send less).</summary>
public readonly record struct WheelEvent(long Ticks, int Delta);

public sealed class WheelResult
{
    public int Events { get; init; }
    public double Notches { get; init; }      // Σ|delta| / 120
    public double UpNotches { get; init; }
    public double DownNotches { get; init; }
    public int Reversals { get; init; }       // a lone step against the direction of a scroll that goes on both sides of it
    public List<double> ReversalAtS { get; init; } = new();
    public bool HighResolution { get; init; } // deltas that are not whole notches
    public double MedianIntervalMs { get; init; }
    public double MinIntervalMs { get; init; }
    public List<Note> Notes { get; init; } = new();
}

/// <summary>
/// Scroll wheel encoder. A worn encoder sends a step the wrong way now and then while the wheel turns one way —
/// the page jumps back. A step against the direction, with the scroll going on the same way right before and after
/// it (within <see cref="RunGapMs"/>), is counted as a reversal. A hand changing direction leaves a pause or keeps
/// going the new way, so it is not counted.
/// </summary>
public static class WheelAnalyzer
{
    public const int Notch = 120;
    public const double RunGapMs = 150;

    public static WheelResult Analyze(IReadOnlyList<WheelEvent> events, long freq)
    {
        Guard.Frequency(freq);
        events = Guard.InTimeOrder(events, e => e.Ticks).Where(e => e.Delta != 0).ToList();
        var notes = new List<Note>();
        int n = events.Count;
        if (n == 0)
        {
            notes.Add(Note.Of(NoteLevel.Info, "wheel.none"));
            return new WheelResult { Notes = notes };
        }
        double ms(long ticks) => ticks * 1000.0 / freq;
        long t0 = events[0].Ticks;

        int reversals = 0;
        var at = new List<double>();
        // Runs of reports with the same direction; a run of one or two reports between two runs going the other way,
        // with no pause at either edge, is a wrong step inside a turn.
        var runs = new List<(int Start, int End, int Sign)>();
        for (int i = 0; i < n; i++)
        {
            int s = Math.Sign(events[i].Delta);
            if (runs.Count > 0 && runs[^1].Sign == s) runs[^1] = (runs[^1].Start, i, s);
            else runs.Add((i, i, s));
        }
        for (int r = 1; r < runs.Count - 1; r++)
        {
            var (start, end, _) = runs[r];
            // At most two notches the wrong way: two reports on a normal wheel, the same distance in many smaller
            // reports on a high-resolution one.
            int against = 0;
            for (int k = start; k <= end; k++) against += Math.Abs(events[k].Delta);
            if (against > 2 * Notch || runs[r - 1].Sign != runs[r + 1].Sign) continue;
            if (ms(events[start].Ticks - events[start - 1].Ticks) > RunGapMs || ms(events[end + 1].Ticks - events[end].Ticks) > RunGapMs) continue;
            reversals++;
            at.Add(ms(events[start].Ticks - t0) / 1000);
        }

        var gaps = new List<double>();
        for (int i = 1; i < n; i++) gaps.Add(ms(events[i].Ticks - events[i - 1].Ticks));
        gaps.Sort();
        double up = events.Where(e => e.Delta > 0).Sum(e => e.Delta) / (double)Notch;
        double down = events.Where(e => e.Delta < 0).Sum(e => -e.Delta) / (double)Notch;
        bool hires = events.Any(e => e.Delta % Notch != 0);

        if (reversals > 0) notes.Add(Note.Of(NoteLevel.Problem, "wheel.reversal", reversals));
        else notes.Add(Note.Of(NoteLevel.Good, "wheel.clean", Math.Round(up + down)));
        if (up == 0 || down == 0) notes.Add(Note.Of(NoteLevel.Info, "wheel.onedir"));
        if (hires) notes.Add(Note.Of(NoteLevel.Info, "wheel.hires"));

        return new WheelResult
        {
            Events = n, Notches = up + down, UpNotches = up, DownNotches = down, Reversals = reversals, ReversalAtS = at,
            HighResolution = hires,
            MedianIntervalMs = gaps.Count > 0 ? Stats.Percentile(gaps, 50) : double.NaN,
            MinIntervalMs = gaps.Count > 0 ? gaps[0] : double.NaN,
            Notes = notes,
        };
    }
}
