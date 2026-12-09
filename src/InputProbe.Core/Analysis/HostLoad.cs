using InputProbe.Core.Capture;

namespace InputProbe.Core.Analysis;

/// <summary>
/// Sets a Delivery result's gaps against the PC's own pauses (<see cref="HostProbe"/>). A gap or delayed report whose
/// interval overlaps a pause of the PC was most likely caused by the PC; gaps while the PC ran on time come from the
/// mouse, its receiver or USB. Only gaps and delayed reports are judged; on-time reports are not affected.
/// </summary>
public static class HostLoad
{
    /// <summary>Pauses shorter than this are too common to mention on their own.</summary>
    public const double NoteStallMs = 2;

    /// <param name="firstTicks">Timestamp of the result's first report (TimeS = 0).</param>
    public static void Apply(DeliveryResult d, long firstTicks, IReadOnlyList<HostStall> stalls, long freq)
    {
        Guard.Frequency(freq);
        d.HostChecked = true;
        d.HostStalls = stalls.Count;
        d.HostLongestStallMs = stalls.Count == 0 ? 0 : stalls.Max(s => (s.End - s.Start) * 1000.0 / freq);
        int gaps = 0, inStalls = 0;
        for (int i = 1; i < d.Classes.Length; i++)
        {
            if (d.Classes[i] is not (IntervalClass.Late or IntervalClass.Delayed)) continue;
            gaps++;
            long a = firstTicks + (long)(d.TimeS[i - 1] * freq), b = firstTicks + (long)(d.TimeS[i] * freq);
            if (stalls.Any(s => s.Start < b && s.End > a)) inStalls++;
        }
        d.HostGapsChecked = gaps;
        d.HostGapsInStalls = inStalls;

        if (d.HostLongestStallMs >= NoteStallMs)
            d.Notes.Add(Note.Of(NoteLevel.Info, "host.stalls", stalls.Count(s => (s.End - s.Start) * 1000.0 / freq >= NoteStallMs), Math.Round(d.HostLongestStallMs, 1)));
        if (gaps == 0) return;
        if (inStalls * 2 >= gaps) d.Notes.Add(Note.Of(NoteLevel.Warning, "host.blame", inStalls, gaps));
        else if (inStalls == 0) d.Notes.Add(Note.Of(NoteLevel.Info, "host.clean", gaps));
        else d.Notes.Add(Note.Of(NoteLevel.Info, "host.some", inStalls, gaps));
    }
}
