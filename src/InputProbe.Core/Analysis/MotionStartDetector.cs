namespace InputProbe.Core.Analysis;

/// <summary>
/// Decides when a delivery run may start: only once the device has moved continuously for a while.
/// A stray count (a nudge while clicking Start) followed by a pause would otherwise be scored as a long gap.
/// </summary>
public sealed class MotionStartDetector
{
    private readonly long _settle;
    private readonly long _maxPause;
    private long _runStart = -1;
    private long _last = -1;

    /// <param name="freq">Timestamp frequency (ticks per second).</param>
    /// <param name="settleS">How long movement must be continuous.</param>
    /// <param name="maxPauseS">Longest pause between motion reports that still counts as continuous.</param>
    public MotionStartDetector(long freq, double settleS = 0.2, double maxPauseS = 0.02)
    {
        Guard.Frequency(freq);
        _settle = (long)(settleS * freq);
        _maxPause = (long)(maxPauseS * freq);
    }

    /// <summary>Feed every motion report. Returns true for the report from which recording should begin.</summary>
    public bool Feed(long ticks)
    {
        if (_last < 0 || ticks - _last > _maxPause) _runStart = ticks;
        _last = ticks;
        return ticks - _runStart >= _settle;
    }

    public void Reset() { _runStart = -1; _last = -1; }
}
