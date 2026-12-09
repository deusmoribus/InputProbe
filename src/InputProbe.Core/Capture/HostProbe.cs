using System.Diagnostics;
using System.Runtime.InteropServices;

namespace InputProbe.Core.Capture;

/// <summary>A stretch of time in which the PC did not run a thread that asked to wake up: [Start, End] in ticks.</summary>
public readonly record struct HostStall(long Start, long End);

/// <summary>
/// Watches whether the PC itself pauses during a test. A high-priority thread waits on a high-resolution timer every
/// millisecond and notes each wake-up that came more than <see cref="StallUs"/> late (an idle PC wakes it up to ~1.5 ms late, so smaller delays are the timer, not a pause) — the time Windows could not
/// run it (drivers, other programs, power management). Mouse gaps that fall into such pauses are likely the PC's
/// doing, not the mouse's. Needs the high-resolution timer (Windows 10 1803 and later); without it the probe does
/// not run. It changes no setting; the timer is released when the probe stops.
/// </summary>
public sealed class HostProbe : IDisposable
{
    public const double StallUs = 2000; // the timer itself wakes up to ~1.5 ms late on an idle PC: only more counts

    private readonly Thread _thread;
    private readonly List<HostStall> _stalls = new();
    private readonly object _lock = new();
    private volatile bool _stop;
    private long _wakes;

    public HostProbe()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "Host probe", Priority = ThreadPriority.Highest };
        _thread.Start();
    }

    /// <summary>False when the high-resolution timer is not available (the probe then reports nothing).</summary>
    public bool Available { get; private set; } = true;

    public long Wakes => Interlocked.Read(ref _wakes);

    public List<HostStall> Stalls() { lock (_lock) return _stalls.ToList(); }

    private void Run()
    {
        IntPtr timer = CreateWaitableTimerExW(IntPtr.Zero, null, CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS);
        if (timer == IntPtr.Zero) { Available = false; return; }
        try
        {
            long freq = Stopwatch.Frequency;
            long stallTicks = (long)(StallUs * freq / 1e6);
            long periodTicks = freq / 1000;
            while (!_stop)
            {
                long dueTime = -10_000; // 1 ms, relative, in 100 ns units
                long before = Stopwatch.GetTimestamp();
                if (!SetWaitableTimer(timer, ref dueTime, 0, IntPtr.Zero, IntPtr.Zero, false)) { Available = false; return; }
                WaitForSingleObject(timer, 100);
                long after = Stopwatch.GetTimestamp();
                Interlocked.Increment(ref _wakes);
                long late = after - before - periodTicks;
                if (late > stallTicks) lock (_lock) _stalls.Add(new HostStall(before + periodTicks, after));
            }
        }
        finally { CloseHandle(timer); }
    }

    public void Dispose()
    {
        _stop = true;
        _thread.Join(500);
    }

    private const uint CREATE_WAITABLE_TIMER_HIGH_RESOLUTION = 0x2;
    private const uint TIMER_ALL_ACCESS = 0x1F0003;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWaitableTimerExW(IntPtr attributes, string? name, uint flags, uint access);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetWaitableTimer(IntPtr timer, ref long dueTime, int period, IntPtr completion, IntPtr arg, bool resume);

    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(IntPtr handle, uint ms);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
}
