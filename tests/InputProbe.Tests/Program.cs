using System.Buffers.Binary;
using System.Reflection;
using InputProbe.Core.Analysis;
using InputProbe.Core.Capture;
using InputProbe.Core.Export;
using InputProbe.Core.Localization;

// "capture-smoke N": runs the real Raw Input capture for N seconds and prints what arrived (manual check).
if (args.Length > 0 && args[0] == "capture-smoke")
{
    int secs = args.Length > 1 ? int.Parse(args[1]) : 5;
    using var cap = new RawInputCapture();
    Console.WriteLine("startup error: " + (cap.StartupError ?? "none"));
    Console.WriteLine("devices: " + string.Join(", ", DeviceEnumerator.List().Select(d => $"{d.Kind}:{d.Name}[{d.VidPid}]")));
    var all = new List<InputEvent>();
    var until = DateTime.UtcNow.AddSeconds(secs);
    while (DateTime.UtcNow < until) { Thread.Sleep(50); cap.Drain(all); }
    foreach (var g in all.GroupBy(e => (e.Kind, e.Device)))
        Console.WriteLine($"{g.Key.Kind} device=0x{g.Key.Device.ToInt64():X}: {g.Count()} events, motion {g.Count(e => e.HasMotion)}, batched {g.Count(e => e.Batched)}");
    Console.WriteLine("total " + all.Count);
    return 0;
}

// "dump-en FILE": writes every English text (key, tab, text with \n escaped) for translators.
if (args.Length > 1 && args[0] == "dump-en")
{
    File.WriteAllLines(args[1], L.All.OrderBy(kv => kv.Key).Select(kv => kv.Key + "\t" + kv.Value.En.Replace("\r", "").Replace("\n", "\\n")));
    return 0;
}

// "host-probe N": runs the PC pause probe for N seconds and prints what it saw (manual check of the threshold).
if (args.Length > 0 && args[0] == "host-probe")
{
    int secs = args.Length > 1 ? int.Parse(args[1]) : 5;
    using var probe = new InputProbe.Core.Capture.HostProbe();
    Thread.Sleep(secs * 1000);
    var st = probe.Stalls();
    double Ms(InputProbe.Core.Capture.HostStall s) => (s.End - s.Start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
    Console.WriteLine($"available {probe.Available}, wakes {probe.Wakes} in {secs} s, stalls >2 ms late: {st.Count}, >2 ms: {st.Count(s => Ms(s) >= 2)}, longest {(st.Count > 0 ? st.Max(Ms) : 0):0.00} ms");
    return 0;
}

// "delivery-csv FILE": re-analyzes the CSV exported from a Delivery run (time_s, class) with the current analyzer.
if (args.Length > 1 && args[0] == "delivery-csv")
{
    const long f = 10_000_000;
    var rows = File.ReadLines(args[1]).Skip(1).Select(l => l.Split(',')).Where(c => c.Length >= 4).ToList();
    var reports = rows.Select(c => new TimedReport((long)Math.Round(double.Parse(c[1], System.Globalization.CultureInfo.InvariantCulture) * f), c[3] == "Batched")).ToList();
    var d = DeliveryAnalyzer.Analyze(reports, f, 0, motionAware: false);
    Console.WriteLine($"rate {d.NominalHz} Hz, score {d.Score}, gaps {d.Gaps}, missed {d.MissedSlots}, delayed {d.Delayed}, delivered {d.DeliveredPct:0.00} %, stalls/longest {d.LongestGapUs:0} us");
    foreach (var n in d.Notes) Console.WriteLine($"  {n.Level} {n.Key} {string.Join(", ", n.Args)} (-{n.Points})");
    return 0;
}

// "system": prints the USB map and the Windows checks of this PC (manual check).
if (args.Length > 0 && args[0] == "system")
{
    var roots = InputProbe.Core.SystemInfo.UsbTree.Build(DeviceEnumerator.List(), out var paths);
    void Print(InputProbe.Core.SystemInfo.UsbNode n, int depth)
    {
        Console.WriteLine($"{new string(' ', depth * 2)}[{n.Kind}] {n.Name}");
        foreach (var d in n.InputDevices) Console.WriteLine($"{new string(' ', depth * 2 + 2)}-> {d.Kind}: {d.Name}");
        foreach (var c in n.Children) Print(c, depth + 1);
    }
    foreach (var r in roots) Print(r, 0);
    foreach (var p in paths) Console.WriteLine($"path: {p.Device.Name} | {p.Controller} | hubs {p.ExternalHubs}");
    foreach (var c in InputProbe.Core.SystemInfo.SystemChecks.Run()) Console.WriteLine($"check: {c.Id} = {c.Value} ({c.Level})");
    return 0;
}

// Minimal dependency-free test runner: every public static void method of Tests is a test.
int passed = 0, failed = 0;
foreach (var m in typeof(Tests).GetMethods(BindingFlags.Public | BindingFlags.Static).OrderBy(m => m.Name))
{
    try { m.Invoke(null, null); passed++; Console.WriteLine($"  ok   {m.Name}"); }
    catch (TargetInvocationException ex) { failed++; Console.WriteLine($"  FAIL {m.Name}: {ex.InnerException?.Message}"); }
}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;

static class Assert
{
    public static void True(bool c, string msg) { if (!c) throw new Exception(msg); }
    public static void Throws<T>(Action a, string what) where T : Exception
    {
        try { a(); } catch (T) { return; }
        throw new Exception(what + ": expected " + typeof(T).Name);
    }
    public static void Near(double actual, double expected, double tol, string what)
    {
        if (double.IsNaN(actual) || Math.Abs(actual - expected) > tol) throw new Exception($"{what}: expected {expected}±{tol}, got {actual}");
    }
}

public static class Tests
{
    const long F = 10_000_000; // 100 ns ticks, like Stopwatch on most PCs
    static long Us(double us) => (long)Math.Round(us * F / 1e6);

    // ---------- synthetic data ----------
    static List<TimedReport> Steady(int hz, double seconds, int motion = 10, double jitterUs = 0, int seed = 1)
    {
        var rnd = new Random(seed);
        double T = 1e6 / hz;
        var list = new List<TimedReport>();
        for (int i = 0; i < hz * seconds; i++)
            list.Add(new TimedReport(Us(i * T + (rnd.NextDouble() - 0.5) * 2 * jitterUs), false, motion));
        return list;
    }

    // ---------- delivery ----------
    public static void Delivery_Perfect1000Hz_Scores10()
    {
        var r = DeliveryAnalyzer.Analyze(Steady(1000, 5), F);
        Assert.True(r.Status == DeliveryStatus.Ok, "status " + r.Status);
        Assert.True(r.NominalHz == 1000, "rate " + r.NominalHz);
        Assert.Near(r.Score, 10, 0.001, "score");
        Assert.Near(r.DeliveredPct, 100, 0.001, "delivered");
        Assert.True(r.Notes.Any(n => n.Key == "delivery.good.clean"), "clean note");
    }

    public static void Delivery_Perfect8000Hz_DetectsRateAndScores10()
    {
        var r = DeliveryAnalyzer.Analyze(Steady(8000, 3, jitterUs: 10), F);
        Assert.True(r.NominalHz == 8000, "rate " + r.NominalHz);
        Assert.Near(r.Score, 10, 0.001, "score");
    }

    public static void Delivery_TinyGap_NotCalledClean()
    {
        // One 3 ms gap in 10 s at 1000 Hz (like a real run): score stays 10, but the note must not claim "no gaps".
        var src = Steady(1000, 10);
        var list = src.Where((_, i) => i != 9372 && i != 9373).ToList();
        var r = DeliveryAnalyzer.Analyze(list, F);
        Assert.Near(r.Score, 10, 0.001, "score");
        Assert.True(!r.Notes.Any(n => n.Key == "delivery.good.clean"), "must not say clean");
        var minor = r.Notes.Single(n => n.Key == "delivery.good.minor");
        Assert.True((int)minor.Args[0] == 1 && (long)minor.Args[1] == 2, "gaps/slots in note");
    }

    public static void Start_StrayNudgeThenPause_WaitsForContinuousMotion()
    {
        // A nudge at t=0, a 52 ms pause, then continuous 1000 Hz movement: the run must start 0.2 s into the movement.
        var d = new MotionStartDetector(F);
        Assert.True(!d.Feed(Us(0)), "nudge must not start");
        long started = -1;
        for (int i = 0; i < 1000 && started < 0; i++)
        {
            long t = Us(52_000 + i * 1000);
            if (d.Feed(t)) started = t;
        }
        Assert.Near(started / (double)F, 0.252, 0.0015, "start time");
    }

    public static void Start_125HzMouse_StillStarts()
    {
        var d = new MotionStartDetector(F);
        bool started = false;
        for (int i = 0; i < 40 && !started; i++) started = d.Feed(Us(i * 8000));
        Assert.True(started, "8 ms spacing is continuous");
    }

    public static void Delivery_HeavyJitter_StillDetects1000AndPenalizes()
    {
        var r = DeliveryAnalyzer.Analyze(Steady(1000, 5, jitterUs: 300), F);
        Assert.True(r.NominalHz == 1000 && r.NominalStandard, "rate " + r.NominalHz);
        Assert.True(r.Notes.Any(n => n.Key == "delivery.cost.jitter"), "jitter note");
        Assert.True(r.Score < 10, "score " + r.Score);
    }

    public static void Delivery_TwoPercentDrops_CountedAndPenalized()
    {
        var src = Steady(1000, 5);
        var dropped = src.Where((_, i) => i % 50 != 25).ToList(); // 2 % missing while moving fast
        var r = DeliveryAnalyzer.Analyze(dropped, F);
        Assert.True(r.MissedSlots == 100, "missed " + r.MissedSlots);
        Assert.Near(r.DeliveredPct, 98, 0.1, "delivered");
        Assert.True(r.Score <= 7, "score should drop, got " + r.Score);
        Assert.True(r.Notes.Any(n => n.Key == "delivery.cost.missed"), "missed note");
    }

    public static void Delivery_SlowMovementGaps_NotPenalized()
    {
        // 8 kHz mouse moved slowly: each report carries 1 count and only every 3rd slot has something to send.
        double T = 125;
        var list = new List<TimedReport>();
        for (int i = 0; i < 8000 * 3; i += 3) list.Add(new TimedReport(Us(i * T), false, 1));
        var r = DeliveryAnalyzer.Analyze(list, F, userHz: 8000);
        Assert.True(r.MissedSlots == 0, "missed " + r.MissedSlots);
        Assert.True(r.SlowGaps > 1000, "slow gaps " + r.SlowGaps);
        Assert.True(r.Status == DeliveryStatus.Limited, "status " + r.Status);
    }

    public static void Delivery_BatchedReports_ExcludedAndReported()
    {
        var src = Steady(1000, 4);
        // every 10th report is drained together with the previous one
        var list = src.Select((x, i) => i % 10 == 5 ? new TimedReport(src[i - 1].Ticks, true, 10) : x).ToList();
        var r = DeliveryAnalyzer.Analyze(list, F);
        Assert.Near(r.BatchedPct, 10, 0.2, "batched %");
        Assert.True(r.Notes.Any(n => n.Key == "delivery.cost.batched"), "batched note");
    }

    public static void Delivery_LongStall_Reported()
    {
        var src = Steady(1000, 4);
        var list = src.Where(x => x.Ticks < Us(2_000_000) || x.Ticks > Us(2_020_000)).ToList(); // 20 ms stall
        var r = DeliveryAnalyzer.Analyze(list, F);
        Assert.Near(r.LongestGapUs, 21000, 1000, "longest");
        Assert.Near(r.LongestGapAtS, 2.02, 0.01, "at");
        Assert.True(r.Notes.Any(n => n.Key == "delivery.cost.stalls"), "stall note");
    }

    public static void Delivery_TooShort_Invalid()
    {
        var r = DeliveryAnalyzer.Analyze(Steady(1000, 0.5), F);
        Assert.True(r.Status == DeliveryStatus.Invalid && r.Score == 0, "should be invalid");
    }

    public static void Delivery_NonStandardRate_Reported()
    {
        var r = DeliveryAnalyzer.Analyze(Steady(133, 6), F, motionAware: false);
        Assert.True(!r.NominalStandard && Math.Abs(r.NominalHz - 133) <= 1, "nominal " + r.NominalHz);
    }

    public static void Delivery_UserRateMismatch_Warned()
    {
        var r = DeliveryAnalyzer.Analyze(Steady(1000, 3), F, userHz: 4000);
        Assert.True(r.Notes.Any(n => n.Key == "delivery.warn.userhz"), "mismatch note");
    }

    // ---------- sensor ----------
    static List<MotionReport> Strokes(IEnumerable<(int Counts, double Seconds)> passes, int hz = 1000, double pauseS = 0.5)
    {
        var list = new List<MotionReport>();
        double t = 0; int dir = 1;
        foreach (var (counts, secs) in passes)
        {
            int n = Math.Max(15, (int)(secs * hz));
            int sent = 0;
            for (int i = 0; i < n; i++)
            {
                int target = (int)Math.Round((double)counts * (i + 1) / n);
                list.Add(new MotionReport(Us(t * 1e6), dir * (target - sent), 0));
                sent = target; t += 1.0 / hz;
            }
            t += pauseS; dir = -dir; // pause at the stop (or none), then go back
        }
        return list;
    }

    public static void Dpi_TenCentimetres_At800()
    {
        int counts = (int)Math.Round(800 * 10 / 2.54); // 3150
        var r = SensorAnalyzer.MeasureDpi(Strokes(Enumerable.Repeat((counts, 0.6), 5)), F, 10, 800);
        Assert.True(r.Strokes.Count == 5, "strokes " + r.Strokes.Count);
        Assert.Near(r.MeasuredCpi, 800, 1, "cpi");
        Assert.True(r.Notes.Any(n => n.Key == "dpi.match"), "match note");
    }

    public static void Accel_None_WhenCountsEqual()
    {
        var passes = new List<(int, double)>();
        for (int i = 0; i < 6; i++) { passes.Add((3150, 1.5)); passes.Add((3150, 0.15)); }
        var r = SensorAnalyzer.MeasureAcceleration(Strokes(passes), F, 800);
        Assert.Near(r.ChangePct, 0, 0.5, "change");
        Assert.True(r.Notes.Any(n => n.Key == "accel.none"), "none note");
    }

    public static void Accel_Positive_Detected()
    {
        var passes = new List<(int, double)>();
        for (int i = 0; i < 6; i++) { passes.Add((3150, 1.5)); passes.Add((3465, 0.15)); } // +10 % when fast
        var r = SensorAnalyzer.MeasureAcceleration(Strokes(passes), F, 800);
        Assert.Near(r.ChangePct, 10, 0.5, "change");
        Assert.True(r.Notes.Any(n => n.Key == "accel.positive"), "positive note");
        Assert.True(r.SlopePctPerMs > 0, "slope");
    }

    public static void Tracking_GlitchCounted()
    {
        var list = Strokes(new[] { (5000, 0.25) });
        // inject a backwards jump in the middle of the fast stroke
        int mid = list.Count / 2;
        list[mid] = new MotionReport(list[mid].Ticks, -40, 0);
        var r = SensorAnalyzer.MeasureTracking(list, F, 800);
        Assert.True(r.Glitches >= 1, "glitches " + r.Glitches);
        Assert.True(r.PeakSpeedMs > 0.4, "peak m/s " + r.PeakSpeedMs);
    }

    // Scenarios from real runs: back-and-forth without pauses, the trip to the Stop button.
    public static void Segment_BackAndForthWithoutPause_SplitsIntoPasses()
    {
        var list = Strokes(Enumerable.Repeat((3000, 1.2), 6), pauseS: 0.001);
        var strokes = SensorAnalyzer.Segment(list, F);
        Assert.True(strokes.Count == 6, "strokes " + strokes.Count);
        Assert.True(strokes.All(s => Math.Abs(s.NetCounts - 3000) < 60), "each pass ~3000 counts");
        Assert.True(strokes.Sum(s => s.Glitches) == 0, "turning around is not a glitch");
    }

    public static void Accel_SlowPassesWithoutPauses_NoFalseAcceleration()
    {
        var passes = new List<(int, double)>();
        for (int i = 0; i < 6; i++) passes.Add((3150, 1.5));
        var slow = Strokes(passes, pauseS: 0.001);
        var fastPasses = Enumerable.Repeat((3150, 0.15), 6).ToList();
        var fast = Strokes(fastPasses);
        long shift = slow[^1].Ticks + Us(600_000);
        var all = slow.Concat(fast.Select(m => new MotionReport(m.Ticks + shift, m.Dx, m.Dy))).ToList();
        var r = SensorAnalyzer.MeasureAcceleration(all, F, 800);
        Assert.Near(r.ChangePct, 0, 2, "change");
        Assert.True(!r.Notes.Any(n => n.Key == "accel.positive" || n.Key == "accel.negative"), "no acceleration claimed");
    }

    public static void Dpi_TripToStopButton_Excluded()
    {
        var passes = Enumerable.Repeat((3150, 0.6), 5).Append((2270, 0.4)).ToList();
        var r = SensorAnalyzer.MeasureDpi(Strokes(passes), F, 10, 800);
        Assert.Near(r.MeasuredCpi, 800, 1, "cpi");
        Assert.True(r.Strokes.Count(s => s.Excluded) == 1, "one excluded");
        Assert.True(r.Notes.Any(n => n.Key == "sensor.excluded"), "excluded note");
        Assert.True(!r.Notes.Any(n => n.Key == "dpi.spread"), "no spread warning after exclusion");
    }

    public static void Trim_ButtonTripsCutAtPauses()
    {
        var list = Strokes(new[] { (500, 0.3), (3150, 0.6), (3150, 0.6), (700, 0.3) });
        var trimmed = SensorAnalyzer.TrimAtPauses(list, head: true, tail: true, F);
        var strokes = SensorAnalyzer.Segment(trimmed, F);
        Assert.True(strokes.Count == 2 && strokes.All(s => Math.Abs(s.NetCounts - 3150) < 2), "only the two real passes remain");
    }

    public static void Accel_UnfixedStops_Flagged()
    {
        var rnd = new Random(3);
        var passes = new List<(int, double)>();
        for (int i = 0; i < 6; i++) { passes.Add(((int)(3150 * (0.9 + 0.2 * rnd.NextDouble())), 1.5)); passes.Add(((int)(3150 * (0.9 + 0.2 * rnd.NextDouble())), 0.15)); }
        var r = SensorAnalyzer.MeasureAcceleration(Strokes(passes), F, 800);
        Assert.True(r.Notes.Any(n => n.Key == "accel.noisy"), "noisy note");
        Assert.True(!r.Notes.Any(n => n.Key == "accel.positive" || n.Key == "accel.negative"), "no confident claim");
    }

    // ---------- clicks / keys ----------
    public static void Clicks_ChatterAndShortPress()
    {
        var e = new List<SwitchEvent>
        {
            new(Us(0), 0, true), new(Us(80_000), 0, false),          // normal click
            new(Us(500_000), 0, true), new(Us(560_000), 0, false),
            new(Us(565_000), 0, true), new(Us(567_000), 0, false),   // bounce: 5 ms gap, 2 ms press
            new(Us(900_000), 1, true), new(Us(990_000), 1, false),
        };
        var r = SwitchAnalyzer.Analyze(e, F);
        var left = r.Switches.Single(s => s.Id == 0);
        Assert.True(left.Presses == 3 && left.Chatter == 1 && left.ShortPresses == 1, $"left {left.Presses}/{left.Chatter}/{left.ShortPresses}");
        Assert.Near(left.MinReleaseToPressMs, 5, 0.01, "gap");
        Assert.True(r.Switches.Single(s => s.Id == 1).Chatter == 0, "right clean");
        Assert.True(r.Notes.Any(n => n.Key == "click.chatter"), "chatter note");
    }

    public static void Keys_RolloverRepeatAndRate()
    {
        var e = new List<(SwitchEvent, bool)>();
        long t = 0;
        // hold 7 keys at once, 1 ms apart (1000 Hz keyboard), each its own report
        for (int k = 0; k < 7; k++) { e.Add((new SwitchEvent(t, 65 + k, true), false)); t += Us(1000); }
        e.Add((new SwitchEvent(t, 65, true), false)); t += Us(1000); // auto-repeat of A
        for (int k = 0; k < 7; k++) { e.Add((new SwitchEvent(t, 65 + k, false), false)); t += Us(1000); }
        for (int rep = 0; rep < 10; rep++)
        {
            t += Us(100_000);
            e.Add((new SwitchEvent(t, 80, true), false)); t += Us(1000);
            e.Add((new SwitchEvent(t, 81, true), false)); t += Us(40_000);
            e.Add((new SwitchEvent(t, 80, false), false)); t += Us(1000);
            e.Add((new SwitchEvent(t, 81, false), false));
        }
        var r = KeyboardAnalyzer.Analyze(e, F);
        Assert.True(r.Switches.MaxSimultaneous == 7, "rollover " + r.Switches.MaxSimultaneous);
        Assert.True(r.Switches.Switches.Single(s => s.Id == 65).Repeats == 1, "repeat");
        Assert.True(r.EstimatedHz == 1000, "rate " + r.EstimatedHz);
    }

    // ---------- gamepad ----------
    public static void Pad_IdleDriftDetected()
    {
        var states = Enumerable.Range(0, 200).Select(i => new PadState { LX = 3300, LY = (short)(i % 2 == 0 ? 50 : -50), RX = 10, RY = -10 }).ToList();
        var r = GamepadAnalyzer.Idle(states);
        Assert.Near(r.Left.OffsetPct, 10.07, 0.1, "left offset");
        Assert.True(r.Notes.Any(n => n.Key == "pad.idle.drift" && (string)n.Args[0] == "L"), "drift note");
        Assert.True(r.Notes.Any(n => n.Key == "pad.idle.center" && (string)n.Args[0] == "R"), "right centred");
    }

    public static void Pad_CircleVsSquare()
    {
        var circle = Enumerable.Range(0, 720).Select(i => (Math.Cos(i * Math.PI / 360) * 32000, Math.Sin(i * Math.PI / 360) * 32000));
        var c = GamepadAnalyzer.RangeStick(circle);
        Assert.Near(c.CircularityErrPct, 0, 0.5, "circle error");
        Assert.Near(c.CoveragePct, 100, 0.01, "coverage");
        Assert.Near(c.OuterPct, 97.7, 0.3, "outer");

        var square = Enumerable.Range(0, 720).Select(i =>
        {
            double a = i * Math.PI / 360, x = Math.Cos(a), y = Math.Sin(a), m = Math.Max(Math.Abs(x), Math.Abs(y));
            return (x / m * 32000, y / m * 32000);
        });
        var s = GamepadAnalyzer.RangeStick(square);
        Assert.True(s.CircularityErrPct > 8, "square error " + s.CircularityErrPct);
    }

    // ---------- raw input parsing ----------
    public static void Parser_AlignedBlocks_MouseKeyboardHid()
    {
        var p = new RawInputParser(8);
        var buf = new byte[256];
        int off = 0;
        // mouse: header 24 + RAWMOUSE 24 = 48
        WriteHeader(buf, off, 0, 48, 0x1111);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(off + 24 + 4), RawMouseButtons.LeftDown);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(off + 24 + 12), -7);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(off + 24 + 16), 3);
        off += 48;
        // keyboard: header 24 + RAWKEYBOARD 16 = 40
        WriteHeader(buf, off, 1, 40, 0x2222);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(off + 24 + 2), 1); // break = key up
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(off + 24 + 6), 0x41);
        off += 40;
        // hid: header 24 + 8 + 5 bytes = 37, padded to 40
        WriteHeader(buf, off, 2, 37, 0x1111);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(off + 24), 5);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(off + 28), 1);
        off += 40;
        // a second mouse report of the first device in the same wake → batched
        WriteHeader(buf, off, 0, 48, 0x1111);
        off += 48;

        var output = new List<InputEvent>();
        p.BeginWake();
        int used = p.ParseBlocks(buf, 4, 123, null, output);
        Assert.True(used == off, $"consumed {used} vs {off}");
        Assert.True(output.Count == 4, "count " + output.Count);
        Assert.True(output[0].Kind == InputKind.Mouse && output[0].Dx == -7 && output[0].Dy == 3 && output[0].ButtonFlags == RawMouseButtons.LeftDown, "mouse");
        Assert.True(output[1].Kind == InputKind.Keyboard && output[1].VKey == 0x41 && output[1].IsKeyUp, "keyboard");
        Assert.True(output[2].Kind == InputKind.Hid && output[2].HidReportSize == 5 && output[2].Batched, "hid (same device as mouse → batched)");
        Assert.True(!output[0].Batched && !output[1].Batched && output[3].Batched, "batched flags");
    }

    static void WriteHeader(byte[] b, int off, uint type, uint size, long device)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(off), type);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(off + 4), size);
        BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(off + 8), device);
    }

    static byte[] MouseBlock(long device)
    {
        var b = new byte[48];
        WriteHeader(b, 0, 0, 48, device);
        return b;
    }

    /// <summary>A HID block with <paramref name="reports"/>, each <paramref name="size"/> bytes, claiming <paramref name="count"/>.</summary>
    static byte[] HidBlock(long device, int size, int count, params byte[][] reports)
    {
        int len = 24 + 8 + reports.Sum(r => r.Length);
        var b = new byte[len];
        WriteHeader(b, 0, 2, (uint)len, device);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(24), size);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(28), count);
        int off = 32;
        foreach (var r in reports) { r.CopyTo(b, off); off += r.Length; }
        return b;
    }

    // Audit P1.2: the WM_INPUT report is mouse A; the first report drained from the queue is mouse B.
    // B did not arrive at the wake-up's timestamp, so it must be batched even though it is B's first report.
    public static void Parser_BufferedReportOfOtherDevice_IsBatched()
    {
        var p = new RawInputParser(8);
        var output = new List<InputEvent>();
        p.BeginWake();
        p.ParseOne(MouseBlock(0xA), 100, null, output);
        var queued = MouseBlock(0xB).Concat(MouseBlock(0xA)).ToArray();
        p.ParseBlocks(queued, 2, 100, null, output, buffered: true);
        Assert.True(output.Count == 3, "count " + output.Count);
        Assert.True(!output[0].Batched, "the message's own report is not batched");
        Assert.True(output[1].Device == 0xB && output[1].Batched, "first queued report of another device is batched");
        Assert.True(output[2].Batched, "queued report of the same device is batched");
        // A new wake-up starts clean again.
        p.BeginWake();
        output.Clear();
        p.ParseOne(MouseBlock(0xB), 200, null, output);
        Assert.True(!output[0].Batched, "next wake-up");
    }

    // Audit P1.4: RAWHID.dwCount > 1 → one event per report, each with its own bytes; later ones are batched.
    public static void Parser_HidPacketWithSeveralReports_GivesEach()
    {
        var p = new RawInputParser(8);
        var output = new List<InputEvent>();
        p.BeginWake();
        p.ParseOne(HidBlock(0xC, 4, 1, new byte[] { 1, 10, 20, 0 }), 5, null, output);
        Assert.True(output.Count == 1 && output[0].HidData!.SequenceEqual(new byte[] { 1, 10, 20, 0 }) && !output[0].Batched, "dwCount 1");

        p.BeginWake();
        output.Clear();
        p.ParseOne(HidBlock(0xC, 4, 3, new byte[] { 1, 10, 0, 0 }, new byte[] { 1, 50, 0, 0 }, new byte[] { 1, 90, 0, 0 }), 6, null, output);
        Assert.True(output.Count == 3, "dwCount 3 → 3 events, got " + output.Count);
        Assert.True(output.Select(e => e.HidData![1]).SequenceEqual(new byte[] { 10, 50, 90 }), "each report keeps its own axis value");
        Assert.True(output.Select(e => e.HidReportIndex).SequenceEqual(new[] { 0, 1, 2 }), "indexes");
        Assert.True(output.All(e => e.HidReportCount == 3 && e.Ticks == 6), "count and shared timestamp");
        Assert.True(!output[0].Batched && output[1].Batched && output[2].Batched, "only the first is timed");
    }

    // A header claiming more reports than the block holds gives only the whole ones.
    public static void Parser_HidCountLargerThanData_TakesWholeReports()
    {
        var p = new RawInputParser(8);
        var output = new List<InputEvent>();
        p.BeginWake();
        p.ParseOne(HidBlock(0xC, 4, 5, new byte[] { 1, 2, 3, 4 }, new byte[] { 5, 6 }), 1, null, output);
        Assert.True(output.Count == 1 && output[0].HidData!.Length == 4, "one whole report, got " + output.Count);
        output.Clear();
        p.BeginWake();
        p.ParseOne(HidBlock(0xC, 0, 1), 1, null, output);
        Assert.True(output.Count == 1 && output[0].HidData == null, "empty report still counts for timing");
    }

    // Audit P1.1: Dispose ends the capture thread (PostQuitMessage on its own thread), repeatedly.
    public static void Capture_StartStop_ThreadEnds()
    {
        for (int i = 0; i < 5; i++)
        {
            var cap = new RawInputCapture();
            Assert.True(cap.StartupError == null, "startup: " + cap.StartupError);
            Assert.True(cap.IsRunning, "running after start");
            cap.Dispose();
            Assert.True(!cap.IsRunning, $"thread still running after Dispose (round {i + 1})");
            cap.Dispose(); // a second Dispose is harmless
        }
    }

    // ---------- input checks (audit P2.2) ----------
    public static void Analyzers_RejectBadParameters()
    {
        var ok = Steady(1000, 3);
        Assert.Throws<ArgumentOutOfRangeException>(() => DeliveryAnalyzer.Analyze(ok, 0), "delivery freq 0");
        Assert.Throws<ArgumentOutOfRangeException>(() => DeliveryAnalyzer.Analyze(ok, F, -1), "delivery userHz -1");
        var motion = new List<MotionReport> { new(0, 1, 0), new(Us(1000), 1, 0) };
        Assert.Throws<ArgumentOutOfRangeException>(() => SensorAnalyzer.MeasureDpi(motion, -5, 10), "dpi freq");
        Assert.Throws<ArgumentOutOfRangeException>(() => SensorAnalyzer.MeasureAcceleration(motion, F, double.NaN), "accel cpi NaN");
        Assert.Throws<ArgumentOutOfRangeException>(() => SensorAnalyzer.MeasureTracking(motion, F, -800), "tracking cpi");
        var clicks = new List<SwitchEvent> { new(0, 0, true), new(Us(50_000), 0, false) };
        Assert.Throws<ArgumentOutOfRangeException>(() => SwitchAnalyzer.Analyze(clicks, 0), "switch freq");
        Assert.Throws<ArgumentOutOfRangeException>(() => SwitchAnalyzer.Analyze(clicks, F, -1), "switch threshold");
        Assert.Throws<ArgumentOutOfRangeException>(() => new MotionStartDetector(0), "motion start freq");
        // A distance of zero or NaN is a "no result", not an exception or a NaN.
        var dpi = SensorAnalyzer.MeasureDpi(motion, F, double.NaN);
        Assert.True(dpi.MeasuredCpi == 0 && dpi.Notes.Count > 0, "dpi NaN distance");
    }

    // Second audit 1.3: a report carries the motion since the previous one, so constant 10 counts per 1 ms report is
    // exactly 10 000 counts/s. Counting the window's first report too gave 12 500 (+25 %).
    public static void Sensor_ConstantSpeed_PeakIsExact()
    {
        foreach (int hz in new[] { 1000, 4000 })
        {
            var r = Enumerable.Range(0, hz / 2).Select(i => new MotionReport(Us(i * 1e6 / hz), 10, 0)).ToList();
            var strokes = SensorAnalyzer.Segment(r, F);
            Assert.True(strokes.Count == 1, $"{hz} Hz: one stroke, got {strokes.Count}");
            Assert.Near(strokes[0].PeakSpeed, 10.0 * hz, 10.0 * hz * 0.01, $"{hz} Hz peak counts/s");
        }
    }

    // Second audit 1.4: intervals longer than 2 s must not make the nominal rate 0 and the period infinite.
    public static void Delivery_VerySlowReports_FinitePeriod()
    {
        var r = Enumerable.Range(0, 6).Select(i => new TimedReport(Us(i * 3e6), false, 5)).ToList();
        var d = DeliveryAnalyzer.Analyze(r, F);
        Assert.True(d.NominalHz >= 1 && double.IsFinite(d.PeriodUs), $"nominal {d.NominalHz}, period {d.PeriodUs}");
        Assert.True(d.Status == DeliveryStatus.Invalid, "too few intervals is still invalid");
    }

    // From a real 1000 Hz run: 1530 µs then 550 µs is one report delivered late, not a lost one. Only an interval
    // that the following reports do not make up for loses slots.
    public static void Delivery_DelayedReport_IsNotMissed()
    {
        var t = new List<double>();
        double now = 0;
        for (int i = 0; i < 5000; i++)
        {
            double dt = 1000;
            if (i % 500 == 100) dt = 1530;        // late…
            else if (i % 500 == 101) dt = 470;    // …and the next one catches up
            else if (i == 2550) dt = 2000;        // a real loss: one slot, nothing catches up
            now += dt;
            t.Add(now);
        }
        // A delay made up by two batched reports (2977 µs, then 0, 0), as in the same run.
        int at = 3800;
        t[at] = t[at - 1] + 2977; t[at + 1] = t[at]; t[at + 2] = t[at];
        for (int i = at + 3; i < t.Count; i++) t[i] = t[i - 1] + 1000;
        var reports = t.Select((us, i) => new TimedReport(Us(us), i > 0 && t[i] == t[i - 1], 10)).ToList();
        var r = DeliveryAnalyzer.Analyze(reports, F);
        Assert.True(r.MissedSlots == 1, "missed " + r.MissedSlots);
        Assert.True(r.Gaps == 1, "gaps " + r.Gaps);
        Assert.True(r.Delayed == 9, "delayed " + r.Delayed); // 8 caught up by a quick report (i = 100…3600) + 1 by two batched
        Assert.True(r.Classes.Count(c => c == IntervalClass.Delayed) == 9, "delayed class");
    }

    // From a real run: 1587, 942, 465 µs is three slots and three reports — the catch-up took two reports, the first
    // of them not clearly early. A real loss (2016 µs, then normal intervals) still counts.
    public static void Delivery_SlowCatchUp_IsNotMissed()
    {
        var t = new List<double> { 0 };
        for (int i = 1; i < 3000; i++)
            t.Add(t[^1] + (i == 1000 ? 1587 : i == 1001 ? 942 : i == 1002 ? 465 : i == 2000 ? 2016 : 1000));
        var r = DeliveryAnalyzer.Analyze(t.Select(us => new TimedReport(Us(us), false, 10)).ToList(), F);
        Assert.True(r.Delayed == 1 && r.MissedSlots == 1 && r.Gaps == 1, $"delayed {r.Delayed}, missed {r.MissedSlots}, gaps {r.Gaps}");
    }

    // From a real XInput run at 125 Hz: 3975 µs, 12018 µs, 3999 µs is a phase jump of the poll, not a lost report.
    public static void Delivery_ControllerPhaseJump_IsNotMissed()
    {
        var t = new List<double> { 0 };
        for (int i = 1; i < 1250; i++) t.Add(t[^1] + (i == 600 ? 3975 : i == 601 ? 12018 : i == 602 ? 3999 : 8000));
        var r = DeliveryAnalyzer.Analyze(t.Select(us => new TimedReport(Us(us), false)).ToList(), F, 0, motionAware: false);
        Assert.True(r.MissedSlots == 0 && r.Delayed == 1, $"missed {r.MissedSlots}, delayed {r.Delayed}");
    }

    static List<(double X, double Y)> Edge(Func<double, double> radius) =>
        Enumerable.Range(0, 3600).Select(i => i * Math.PI / 1800).Select(a =>
        {
            double r = Math.Min(radius(a), 1.5);
            return (Math.Clamp(r * Math.Cos(a) * 32767, -32768, 32767), Math.Clamp(r * Math.Sin(a) * 32767, -32768, 32767));
        }).ToList();

    // From a real Range run: radius 1.0 on the axes and 1.414 on the diagonals is a square output, not uneven travel.
    public static void Range_SquareOutput_IsRecognized()
    {
        var square = GamepadAnalyzer.RangeStick(Edge(a => 1 / Math.Max(Math.Abs(Math.Cos(a)), Math.Abs(Math.Sin(a)))));
        Assert.True(square.SquareOutput, $"square, out-of-round {square.CircularityErrPct:0.0}");
        Assert.Near(square.OuterPct, 100, 1, "square outer");
        var circle = GamepadAnalyzer.RangeStick(Edge(_ => 0.98));
        Assert.True(!circle.SquareOutput && circle.CircularityErrPct < 1, "circle");
        var lumpy = GamepadAnalyzer.RangeStick(Edge(a => 0.95 + 0.1 * Math.Sin(3 * a)));
        Assert.True(!lumpy.SquareOutput && lumpy.CircularityErrPct > 4, $"worn stick is not square ({lumpy.CircularityErrPct:0.0})");
    }

    public static void Idle_ExactZero_SaysDeadzone()
    {
        var still = Enumerable.Repeat(new InputProbe.Core.Capture.PadState(), 100).ToList();
        var r = GamepadAnalyzer.Idle(still);
        Assert.True(r.Notes.Count(n => n.Key == "pad.idle.deadzone") == 2, "both sticks");
        var noisy = Enumerable.Range(0, 100).Select(i => new InputProbe.Core.Capture.PadState { LX = (short)(i % 3 * 40), RX = 30 }).ToList();
        Assert.True(!GamepadAnalyzer.Idle(noisy).Notes.Any(n => n.Key == "pad.idle.deadzone"), "a live stick has no deadzone note");
    }

    public static void Delivery_OutOfOrderInput_SameAsSorted()
    {
        var sorted = Steady(1000, 4, jitterUs: 30);
        var shuffled = sorted.OrderBy(_ => Random.Shared.Next()).ToList();
        var a = DeliveryAnalyzer.Analyze(sorted, F);
        var b = DeliveryAnalyzer.Analyze(shuffled, F);
        Assert.True(a.Score == b.Score && a.NominalHz == b.NominalHz && a.MedianUs == b.MedianUs, "same result");
    }

    public static void Delivery_AllBatchedOrSameTime_InvalidWithoutNaN()
    {
        var batched = Enumerable.Range(0, 500).Select(i => new TimedReport(Us(i * 1000), i > 0, 5)).ToList();
        var same = Enumerable.Range(0, 500).Select(_ => new TimedReport(Us(1000), false, 5)).ToList();
        foreach (var (name, list) in new[] { ("all batched", batched), ("one timestamp", same) })
        {
            var r = DeliveryAnalyzer.Analyze(list, F);
            Assert.True(r.Status == DeliveryStatus.Invalid, name + ": status " + r.Status);
            Assert.True(double.IsFinite(r.Score) && double.IsFinite(r.AverageHz) && double.IsFinite(r.DurationS), name + ": finite numbers");
        }
    }

    public static void DeviceIds_ParsedFromPaths()
    {
        var (v, p) = DeviceEnumerator.ParseIds(@"\\?\HID#VID_046D&PID_C547&MI_01&Col01#8&1d1e2c&0&0000#{378de44c-56ef-11d1-bc8c-00a0c91405dd}");
        Assert.True(v == 0x046D && p == 0xC547, $"usb {v:X4}:{p:X4}");
        var (bv, bp) = DeviceEnumerator.ParseIds(@"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002054c_PID&0ce6&Col01#9&...");
        Assert.True(bv == 0x054C && bp == 0x0CE6, $"bt {bv:X4}:{bp:X4}");
        Assert.True(DeviceEnumerator.GuessConnection(@"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002054c") == Connection.Bluetooth, "bt conn");
    }

    // ---------- localization / export ----------
    public static void Localization_EveryKeyHasBothLanguages()
    {
        foreach (var (k, v) in L.All)
            Assert.True(!string.IsNullOrWhiteSpace(v.Ru) && !string.IsNullOrWhiteSpace(v.En), "empty text for " + k);
    }

    // ---------- 0.2: history, report, USB map, HID sticks ----------
    // The folder is read once; Add/Delete/Clear keep the copy in memory the same as the disk.
    public static void History_CacheMatchesDisk()
    {
        string dir = Path.Combine(Path.GetTempPath(), "inputprobe-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new InputProbe.Core.History.HistoryStore(dir);
            Assert.True(store.List().Count == 0, "empty");
            var h = new ExportHeader("InputProbe", "0.3.5", "controller-range", DateTimeOffset.UtcNow, "Pad", "", "", "Windows");
            var range = GamepadAnalyzer.Range(new List<InputProbe.Core.Capture.PadState> { new() { LeftTrigger = 255, RightTrigger = 128 } });
            var a = store.Add(h, range);
            var cached = store.List();
            var fromDisk = new InputProbe.Core.History.HistoryStore(dir).List();
            Assert.True(cached.Count == 1 && fromDisk.Count == 1 && cached[0].Id == fromDisk[0].Id, "added once, same id");
            Assert.True(cached[0].Metrics.Select(m => m.Name).SequenceEqual(fromDisk[0].Metrics.Select(m => m.Name)), "same metrics");
            Assert.True(fromDisk[0].Get("Left trigger steps") != null, "trigger steps are in the summary");
            store.Delete(a.Id);
            Assert.True(store.List().Count == 0 && new InputProbe.Core.History.HistoryStore(dir).List().Count == 0, "deleted in both");
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    // A saved run's report carries its findings again, formatted as when measured; two runs give an A vs B table.
    public static void History_ReportsWithNotesAndCompare()
    {
        string dir = Path.Combine(Path.GetTempPath(), "inputprobe-test-" + Guid.NewGuid().ToString("N"));
        var lang = L.Current;
        try
        {
            L.Current = Lang.En;
            var store = new InputProbe.Core.History.HistoryStore(dir);
            var h = new ExportHeader("InputProbe", "0.3.5", "mouse-delivery", DateTimeOffset.UtcNow, "Test mouse", "1234:5678", "Usb", "Windows");
            var worse = DeliveryAnalyzer.Analyze(Steady(1000, 5).Where((_, i) => i % 50 != 25).ToList(), F);
            store.Add(h, worse);
            Thread.Sleep(20);
            store.Add(h, DeliveryAnalyzer.Analyze(Steady(1000, 5), F));
            var runs = new InputProbe.Core.History.HistoryStore(dir).List().OrderBy(r => r.AtUtc).ToList();

            var notes = MarkdownReport.StoredNotes(runs[0]);
            Assert.True(notes.Count == worse.Notes.Count, $"notes {notes.Count} vs {worse.Notes.Count}");
            string missedNow = L.Format(worse.Notes.First(n => n.Key == "delivery.cost.missed"));
            string report = MarkdownReport.FromHistory(runs[0]);
            Assert.True(report.Contains(missedNow), "the stored finding reads as it did: " + missedNow);
            Assert.True(report.Contains(" UTC"), "time in UTC");

            string cmp = MarkdownReport.Compare(runs[0], runs[1]);
            Assert.True(cmp.Contains("| Delivery score |") && cmp.Contains("A vs B") && cmp.Contains(L.T("hist.better")), "compare table");
        }
        finally { L.Current = lang; if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    // The diagnostics copy carries names, never device paths or instance IDs.
    public static void Diagnostics_NoPathsOrIds()
    {
        var dev = new DeviceInfo((IntPtr)1, InputKind.Mouse, @"\\?\HID#VID_1234&PID_5678#7&abc123&0&0000#{378de44c-56ef-11d1-bc8c-00a0c91405dd}", "Test Mouse", 0x1234, 0x5678, 1, 2, Connection.Usb);
        var kbd = dev with { Handle = (IntPtr)2, Kind = InputKind.Keyboard };
        var paths = new List<InputProbe.Core.SystemInfo.UsbPath>
        {
            new(dev, "USB xHCI Compliant Host Controller", 1, new() { @"USB\VID_1234&PID_5678\SERIAL0001" }),
            new(kbd, "USB xHCI Compliant Host Controller", 1, new() { @"USB\VID_1234&PID_5678\SERIAL0001" }),
        };
        var checks = new List<InputProbe.Core.SystemInfo.Check>
        {
            new("timer", "1.0 ms", NoteLevel.Good),
            new("power-plan", "Plan of Ivan", NoteLevel.Info, "Custom plan"),
        };
        string md = InputProbe.Core.SystemInfo.DiagnosticsReport.Build(checks, paths, "Microsoft Windows NT 10.0.19045.0", "0.3.5");
        Assert.True(md.Contains("Test Mouse (1234:5678) | Mouse, Keyboard |") && md.Contains("xHCI") && md.Contains("| 1 |"), "one row per device, controller, hubs");
        Assert.True(md.Split('\n').Count(l => l.Contains("Test Mouse")) == 1, "interfaces of one device are one row");
        Assert.True(!md.Contains("abc123") && !md.Contains("SERIAL0001") && !md.Contains(@"\\?\"), "no path, instance ID or serial");
        Assert.True(md.Contains("Custom plan") && !md.Contains("Ivan"), "a plan name the user typed stays private");
    }

    // ---------- wheel ----------
    static List<WheelEvent> Scroll(params (int Sign, int Count, double GapMs)[] parts)
    {
        var list = new List<WheelEvent>();
        double t = 0;
        foreach (var (sign, count, gap) in parts)
            for (int i = 0; i < count; i++) { t += gap; list.Add(new WheelEvent(Us(t * 1000), sign * WheelAnalyzer.Notch)); }
        return list;
    }

    public static void Wheel_ReversalsInsideAScroll()
    {
        var clean = WheelAnalyzer.Analyze(Scroll((-1, 30, 40), (1, 30, 400)), F); // down, a pause, then up
        Assert.True(clean.Reversals == 0 && clean.Notches == 60 && clean.UpNotches == 30, $"clean: {clean.Reversals} rev, {clean.Notches} notches");
        var one = WheelAnalyzer.Analyze(Scroll((-1, 15, 40), (1, 1, 40), (-1, 15, 40)), F);
        Assert.True(one.Reversals == 1 && one.Notes.Any(n => n.Key == "wheel.reversal"), "one wrong step");
        var two = WheelAnalyzer.Analyze(Scroll((-1, 15, 40), (1, 2, 30), (-1, 15, 40)), F);
        Assert.True(two.Reversals == 1, "two wrong steps in a row are one reversal");
        var turn = WheelAnalyzer.Analyze(Scroll((-1, 15, 40), (1, 15, 40)), F);
        Assert.True(turn.Reversals == 0, "turning the wheel back for good is not a reversal");
        var paused = WheelAnalyzer.Analyze(Scroll((-1, 15, 40), (1, 1, 500), (-1, 15, 500)), F);
        Assert.True(paused.Reversals == 0, "a single step after a pause is the hand, not the encoder");
        // High-resolution wheel: a one-notch kick back split into four 30-unit reports is still one reversal.
        var hr = new List<WheelEvent>();
        double ht = 0;
        foreach (int d in Enumerable.Repeat(-30, 40).Concat(Enumerable.Repeat(30, 4)).Concat(Enumerable.Repeat(-30, 40))) { ht += 8000; hr.Add(new WheelEvent(Us(ht), d)); }
        Assert.True(WheelAnalyzer.Analyze(hr, F).Reversals == 1, "high-res kick back");
        var hrTurn = new List<WheelEvent>();
        ht = 0;
        foreach (int d in Enumerable.Repeat(-30, 40).Concat(Enumerable.Repeat(30, 12)).Concat(Enumerable.Repeat(-30, 40))) { ht += 8000; hrTurn.Add(new WheelEvent(Us(ht), d)); }
        Assert.True(WheelAnalyzer.Analyze(hrTurn, F).Reversals == 0, "three notches back is the hand");
        var hires = WheelAnalyzer.Analyze(new List<WheelEvent> { new(0, -40), new(Us(5000), -40), new(Us(10000), -40) }, F);
        Assert.True(hires.HighResolution && Math.Abs(hires.Notches - 1) < 1e-9, "high-resolution wheel");
        Assert.True(WheelAnalyzer.Analyze(new List<WheelEvent>(), F).Notes.Single().Key == "wheel.none", "no wheel");
    }

    // ---------- angle snapping ----------
    static List<MotionReport> Swipes(params Func<int, (int Dx, int Dy)>[] strokes)
    {
        var list = new List<MotionReport>();
        double t = 0;
        foreach (var s in strokes)
        {
            for (int i = 0; i < 300; i++) { t += 1000; var (dx, dy) = s(i); list.Add(new MotionReport(Us(t), dx, dy)); }
            t += 300_000; // a pause between swipes
        }
        return list;
    }

    public static void Tracking_AngleSnapping_OnlyWhenPerfectlyStraight()
    {
        var rnd = new Random(3);
        (int, int) Hand(int i) => (10, rnd.Next(12) == 0 ? (rnd.Next(2) == 0 ? 1 : -1) : 0); // a real hand drifts across
        (int, int) Snapped(int i) => (10, 0);
        var human = SensorAnalyzer.MeasureTracking(Swipes(Hand, Hand, Hand), F, 0);
        Assert.True(human.AxisLockedStrokes == 0 && !human.Notes.Any(n => n.Key == "track.snapping"), "a hand is not snapped");
        var snapped = SensorAnalyzer.MeasureTracking(Swipes(Snapped, Snapped, Hand), F, 0);
        Assert.True(snapped.AxisLockedStrokes == 2 && snapped.Notes.Any(n => n.Key == "track.snapping"), $"snapped: {snapped.AxisLockedStrokes}");
        var shortOnes = SensorAnalyzer.MeasureTracking(Swipes(i => (5, 0), i => (5, 0)), F, 0); // 1500 counts: too short to tell
        Assert.True(shortOnes.AxisLockedStrokes == 0, "short swipes are not judged");
    }

    // ---------- wake-up ----------
    public static void Wake_SettleAndBatches()
    {
        // Asleep: 5 reports at once, then 3 ms intervals for 30 ms, then a steady 1000 Hz.
        var r = new List<TimedReport>();
        for (int i = 0; i < 5; i++) r.Add(new TimedReport(0, i > 0, 10));
        double t = 0;
        for (int i = 0; i < 10; i++) { t += 3000; r.Add(new TimedReport(Us(t), false, 10)); }
        double settledAt = t;
        while (t < 600_000) { t += 1000; r.Add(new TimedReport(Us(t), false, 10)); }
        var w = WakeAnalyzer.Analyze(r, F, 10);
        Assert.True(w.NominalHz == 1000, "rate " + w.NominalHz);
        Assert.Near(w.SettleMs, settledAt / 1000, 0.01, "settle");
        Assert.True(w.BatchedFirst100Ms == 4 && w.Notes.Any(n => n.Key == "wake.settle.slow") && w.Notes.Any(n => n.Key == "wake.limit"), "batched + slow + limit note");

        var awake = WakeAnalyzer.Analyze(Enumerable.Range(0, 600).Select(i => new TimedReport(Us(i * 1000.0), false, 10)).ToList(), F, 10);
        Assert.True(awake.SettleMs == 0 && awake.Notes.Any(n => n.Key == "wake.settle.fast"), "a wired mouse settles at once");
        Assert.True(WakeAnalyzer.Analyze(r.Take(10).ToList(), F, 10).Notes.Any(n => n.Key == "wake.few"), "too few reports");
        var allBatched = WakeAnalyzer.Analyze(Enumerable.Range(0, 40).Select(i => new TimedReport(0, i > 0, 10)).ToList(), F, 10);
        Assert.True(allBatched.Notes.Any(n => n.Key == "wake.unsettled") && allBatched.NominalHz == 0, "all batched: no rate, no NaN period");
    }

    // ---------- v0.5 ----------
    public static void Triggers_DeadzonesOnlyWhenTheJumpStandsOut()
    {
        byte[] Pull(int from, int to, int step) => Enumerable.Range(0, 1000).Select(i => from + i * step).TakeWhile(v => v <= to).Select(v => (byte)v).ToArray();
        var smooth = GamepadAnalyzer.TriggerProfile(Pull(1, 255, 2).Append((byte)255));
        Assert.True(!smooth.StartJump && !smooth.EndJump && !smooth.TooFast, "a smooth trigger has no deadzone");
        var startDz = GamepadAnalyzer.TriggerProfile(Pull(40, 255, 2).Append((byte)255));
        Assert.True(startDz.StartJump && startDz.First == 40, "0 → 40 is a start deadzone");
        var endDz = GamepadAnalyzer.TriggerProfile(Pull(1, 220, 2).Append((byte)255));
        Assert.True(endDz.EndJump && !endDz.StartJump, "219 → 255 is an end deadzone");
        var coarse = GamepadAnalyzer.TriggerProfile(Pull(16, 255, 16).Append((byte)255));
        Assert.True(!coarse.StartJump, "a coarse trigger with 16-unit steps is not a deadzone");
        Assert.True(GamepadAnalyzer.TriggerProfile(new byte[] { 0, 128, 255 }).TooFast, "three values: pulled too fast to judge");
    }

    public static void Delivery_HistogramIsStoredAndReadBack()
    {
        string dir = Path.Combine(Path.GetTempPath(), "inputprobe-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var d = DeliveryAnalyzer.Analyze(Steady(1000, 4), F);
            Assert.True(d.Histogram.Length == DeliveryAnalyzer.HistogramBins + 1 && d.Histogram[20] > 3500, "most intervals in the 1.0T bin");
            var store = new InputProbe.Core.History.HistoryStore(dir);
            store.Add(new ExportHeader("InputProbe", "0.5.0", "mouse-delivery", DateTimeOffset.UtcNow, "", "", "", ""), d);
            var back = new InputProbe.Core.History.HistoryStore(dir).List()[0].Histogram();
            Assert.True(back != null && back.SequenceEqual(d.Histogram), "the histogram survives History");
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    public static void Tracking_CrossJitter_OnlyWhenItFlipsAlmostEveryTime()
    {
        int k = 0;
        var jitter = SensorAnalyzer.MeasureTracking(Swipes(i => (10, ++k % 2 == 0 ? 1 : -1), i => (10, ++k % 2 == 0 ? 1 : -1)), F, 0);
        Assert.True(jitter.CrossFlipPct > 90 && jitter.Notes.Any(n => n.Key == "track.jitter"), $"alternating cross axis: {jitter.CrossFlipPct:0}%");
        var rnd = new Random(5);
        var random = SensorAnalyzer.MeasureTracking(Swipes(i => (10, rnd.Next(4) == 0 ? (rnd.Next(2) == 0 ? 1 : -1) : 0), i => (10, rnd.Next(4) == 0 ? (rnd.Next(2) == 0 ? 1 : -1) : 0)), F, 0);
        Assert.True(random.Notes.Any(n => n.Key == "track.jitter"), $"cross-axis steps in random directions are noise, not a hand: {random.CrossFlipPct:0}%");
        var drift = SensorAnalyzer.MeasureTracking(Swipes(i => (10, i % 3 == 0 ? (i < 150 ? 1 : -1) : 0), i => (10, i % 3 == 0 ? 1 : 0)), F, 0);
        Assert.True(drift.CrossFlipPct < 20 && !drift.Notes.Any(n => n.Key == "track.jitter"), $"a hand drifts one way: {drift.CrossFlipPct:0}%");
    }

    // ---------- v0.6 ----------
    public static void Portable_OnlyWithTheMarkerFile()
    {
        string dir = Path.Combine(Path.GetTempPath(), "inputprobe-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            Assert.True(!InputProbe.Core.DataFolder.Resolve(dir).StartsWith(dir), "no marker: %AppData%");
            File.WriteAllText(Path.Combine(dir, "portable.txt"), "");
            Assert.True(InputProbe.Core.DataFolder.Resolve(dir) == Path.Combine(dir, "InputProbe-data"), "portable.txt: next to the exe");
            File.Delete(Path.Combine(dir, "portable.txt"));
            File.WriteAllText(Path.Combine(dir, "portable-not.txt"), "");
            Assert.True(!InputProbe.Core.DataFolder.Resolve(dir).StartsWith(dir), "a similar name is not the marker");
        }
        finally { Directory.Delete(dir, true); }
    }

    // Every result the program saves can be read back by Import, and the summary is the same.
    public static void Import_ReadsEverySavedResult()
    {
        var h = new ExportHeader("InputProbe", "0.6.0", "", DateTimeOffset.Parse("2026-12-01T10:00:00Z"), "Test device", "1234:5678", "Usb", "Windows");
        var samples = new (string Test, object Result)[]
        {
            ("mouse-delivery", DeliveryAnalyzer.Analyze(Steady(1000, 4), F)),
            ("sensor-tracking", SensorAnalyzer.MeasureTracking(Swipes(i => (10, 0), i => (-10, 1)), F, 1600)),
            ("mouse-clicks", SwitchAnalyzer.Analyze(new List<SwitchEvent> { new(0, 0, true), new(Us(80_000), 0, false) }, F)),
            ("controller-range", GamepadAnalyzer.Range(new List<InputProbe.Core.Capture.PadState> { new() { LeftTrigger = 200 } })),
            ("mouse-wakeup", WakeAnalyzer.Analyze(Enumerable.Range(0, 600).Select(i => new TimedReport(Us(i * 1000.0), false)).ToList(), F, 10)),
        };
        foreach (var (test, result) in samples)
        {
            string json = ResultExporter.ToJson(h with { Test = test }, result);
            var (header, back) = ResultImporter.Read(json);
            Assert.True(header.Test == test && header.At == h.At && back.GetType() == result.GetType(), test + ": type and header");
            var a = InputProbe.Core.History.Summary.For(result).Select(m => $"{m.Name}={m.Value:0.###}");
            var b = InputProbe.Core.History.Summary.For(back).Select(m => $"{m.Name}={m.Value:0.###}");
            Assert.True(a.SequenceEqual(b), test + ": same summary after import");
        }
        var d = (DeliveryResult)ResultImporter.Read(ResultExporter.ToJson(h with { Test = "mouse-delivery" }, samples[0].Result)).Result;
        Assert.True(d.Histogram.Length == 61, "the histogram travels with the file");
        foreach (var bad in new[] { "not json", "{}", "{\"schema\":\"other\"}", "{\"schema\":\"inputprobe-1\",\"header\":{\"Test\":\"nope\"},\"result\":{}}" })
            Assert.Throws<InvalidDataException>(() => ResultImporter.Read(bad), "rejects: " + bad);
    }

    public static void Import_KeepsTimeAndIsMarked()
    {
        string dir = Path.Combine(Path.GetTempPath(), "inputprobe-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new InputProbe.Core.History.HistoryStore(dir);
            var h = new ExportHeader("InputProbe", "0.6.0", "mouse-delivery", DateTimeOffset.Parse("2026-11-30T08:00:00Z"), "Other mouse", "", "", "");
            var rec = store.Add(h, DeliveryAnalyzer.Analyze(Steady(1000, 4), F), imported: true);
            var back = new InputProbe.Core.History.HistoryStore(dir).List().Single();
            Assert.True(back.Imported && back.AtUtc == h.At && back.Id == rec.Id, "imported run keeps its time and the mark");
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    // Gaps that fall into a PC pause are put down to the PC; gaps while it ran on time, to the mouse.
    public static void HostLoad_MatchesGapsWithPcPauses()
    {
        var t = new List<double> { 0 };
        for (int i = 1; i < 4000; i++) t.Add(t[^1] + (i == 1000 || i == 3000 ? 3000 : 1000));
        var reports = t.Select(us => new TimedReport(Us(us), false, 10)).ToList();
        var d = DeliveryAnalyzer.Analyze(reports, F);
        Assert.True(d.Gaps == 2, "two gaps " + d.Gaps);
        long first = reports[0].Ticks;
        long gapEnd = Us(t[1000]);
        var stalls = new List<InputProbe.Core.Capture.HostStall> { new(gapEnd - Us(2500), gapEnd - Us(100)) };
        HostLoad.Apply(d, first, stalls, F);
        Assert.True(d.HostChecked && d.HostGapsChecked == 2 && d.HostGapsInStalls == 1, $"1 of 2 in a pause: {d.HostGapsInStalls}/{d.HostGapsChecked}");
        Assert.True(d.Notes.Any(n => n.Key == "host.blame") && d.Notes.Any(n => n.Key == "host.stalls"), "half in pauses: blamed on the PC, pause noted");
        var clean = DeliveryAnalyzer.Analyze(reports, F);
        HostLoad.Apply(clean, first, new List<InputProbe.Core.Capture.HostStall>(), F);
        Assert.True(clean.Notes.Any(n => n.Key == "host.clean") && clean.HostGapsInStalls == 0, "no pauses: the mouse side");
    }

    public static void HostProbe_Runs()
    {
        using var probe = new InputProbe.Core.Capture.HostProbe();
        Thread.Sleep(300);
        Assert.True(!probe.Available || probe.Wakes > 50, $"wakes {probe.Wakes}");
    }

    public static void DeliveryRepeat_ShowsTheMedianPartAndSpread()
    {
        // Three 4 s stretches: clean, a few gaps, many gaps.
        var t = new List<double> { 0 };
        for (int i = 1; i < 12000; i++) t.Add(t[^1] + (i > 4000 && i % 400 == 0 ? 2000 : i > 8000 && i % 50 == 0 ? 2000 : 1000));
        var rep = DeliveryRepeat.Analyze(t.Select(us => new TimedReport(Us(us), false, 10)).ToList(), F, 3);
        Assert.True(rep is { } r && r.Result.RepeatScores.Length == 3, "three parts");
        var s = rep!.Value.Result.RepeatScores;
        Assert.True(rep.Value.Result.Score == s.OrderBy(x => x).ElementAt(1), "the median part is shown");
        Assert.True(rep.Value.Result.Notes[0].Key == "delivery.repeat.varies", "spread " + (s.Max() - s.Min()));
        var lang = L.Current;
        try
        {
            L.Current = Lang.Ru; // a decimal comma here must not end up in the stored text
            var again = DeliveryRepeat.Analyze(t.Select(us => new TimedReport(Us(us), false, 10)).ToList(), F, 3)!.Value.Result;
            Assert.True(!((string)again.Notes[0].Args[0]).Contains(','), "scores stored without the locale: " + again.Notes[0].Args[0]);
        }
        finally { L.Current = lang; }
        Assert.True(DeliveryRepeat.Analyze(Steady(1000, 3), F, 3) == null, "1 s parts are too short: no repeat");
    }

    // Note keys built from a prefix must exist in every language.
    public static void Localization_PrefixedNoteKeysExist()
    {
        var keys = L.All.Select(kv => kv.Key).ToHashSet();
        foreach (var prefix in new[] { "click", "key", "padbtn" })
            foreach (var k in new[] { ".none", ".clean", ".chatter", ".short" })
                Assert.True(keys.Contains(prefix + k), "missing " + prefix + k);
    }

    public static void History_SaveListCompareDelete()
    {
        string dir = Path.Combine(Path.GetTempPath(), "inputprobe-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new InputProbe.Core.History.HistoryStore(dir);
            var h = new ExportHeader("InputProbe", "0.2.0", "mouse-delivery", DateTimeOffset.UtcNow, "Test mouse", "1234:5678", "Usb", "Windows");
            var worse = DeliveryAnalyzer.Analyze(Steady(1000, 5).Where((_, i) => i % 50 != 25).ToList(), F);
            var better = DeliveryAnalyzer.Analyze(Steady(1000, 5), F);
            var a = store.Add(h, worse);
            Thread.Sleep(20);
            var b = store.Add(h, better);
            var list = store.List();
            Assert.True(list.Count == 2 && list[0].Id == b.Id, "listed newest first");
            Assert.True(!File.ReadAllText(Directory.GetFiles(dir)[0]).Contains("IntervalUs"), "series not stored");
            var rows = InputProbe.Core.History.HistoryStore.Compare(list[1], list[0]);
            var score = rows.Single(r => r.Name == "Delivery score");
            Assert.True(score.Verdict == 1 && score.Delta > 0, "score improved");
            Assert.True(rows.Single(r => r.Name == "Missed slots").Verdict == 1, "fewer missed slots is better");
            Assert.True(rows.Single(r => r.Name == "Report rate").Verdict == 0, "rate is not rated");
            store.Delete(a.Id);
            Assert.True(store.List().Count == 1, "deleted");
            Assert.True(store.Clear() == 1 && store.List().Count == 0, "cleared");
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    public static void Summary_CompareDirections()
    {
        Assert.True(InputProbe.Core.History.Summary.Compare(InputProbe.Core.History.Better.Lower, 10, 5) == 1, "lower is better");
        Assert.True(InputProbe.Core.History.Summary.Compare(InputProbe.Core.History.Better.CloserToZero, -1, 4) == -1, "closer to zero");
        Assert.True(InputProbe.Core.History.Summary.Compare(InputProbe.Core.History.Better.Higher, 100, 100.2) == 0, "within 0.5% is the same");
    }

    public static void Report_HasNumbersAndNoPrivateData()
    {
        var r = DeliveryAnalyzer.Analyze(Steady(1000, 5), F);
        var h = new ExportHeader("InputProbe", "0.2.0", "mouse-delivery", DateTimeOffset.UtcNow, "Test mouse", "1234:5678", "Usb", "Microsoft Windows NT 10.0.19045.0");
        string md = MarkdownReport.Build(h, r);
        Assert.True(md.Contains("Mouse Delivery") && md.Contains("| Delivery score | 10.0/10 |") && md.Contains("1234:5678"), "content");
        // The repository link is public on purpose; check everything else.
        string rest = md.Replace("https://github.com/deusmoribus/InputProbe", "");
        Assert.True(!rest.Contains(Environment.UserName, StringComparison.OrdinalIgnoreCase)
            && !rest.Contains(Environment.MachineName, StringComparison.OrdinalIgnoreCase) && !rest.Contains(@"\\?\"), "no user, machine or path");
    }

    public static void Usb_InstanceIdAndClassify()
    {
        string id = InputProbe.Core.SystemInfo.UsbTree.InstanceIdFromPath(@"\\?\HID#VID_046D&PID_C547&MI_01&Col01#8&1d1e2c&0&0000#{378de44c-56ef-11d1-bc8c-00a0c91405dd}");
        Assert.True(id == @"HID\VID_046D&PID_C547&MI_01&Col01\8&1d1e2c&0&0000", id);
        Assert.True(InputProbe.Core.SystemInfo.UsbTree.Classify(@"USB\ROOT_HUB30\4&1", "USBHUB3") == InputProbe.Core.SystemInfo.UsbNodeKind.RootHub, "root hub");
        Assert.True(InputProbe.Core.SystemInfo.UsbTree.Classify(@"USB\VID_05E3&PID_0610\5&2", "USBHUB3") == InputProbe.Core.SystemInfo.UsbNodeKind.Hub, "hub");
        Assert.True(InputProbe.Core.SystemInfo.UsbTree.Classify(@"PCI\VEN_8086&DEV_43ED\3&1", "USBXHCI") == InputProbe.Core.SystemInfo.UsbNodeKind.HostController, "controller");
        Assert.True(InputProbe.Core.SystemInfo.UsbTree.Classify(@"USB\VID_3554&PID_F50D\6&3", "usbccgp") == InputProbe.Core.SystemInfo.UsbNodeKind.Composite, "composite");
    }

    public static void Hid_AxisMapping_DualSenseAndXbox()
    {
        HidAxis A(ushort u, ushort page = 1) => new(page, u, 0, 255, 8);
        var ds = HidAxisMap.Choose(new[] { A(0x30), A(0x31), A(0x32), A(0x35), A(0x33), A(0x34) });
        Assert.True(ds.RX!.Value.Usage == 0x32 && ds.RY!.Value.Usage == 0x35 && ds.LT!.Value.Usage == 0x33 && !ds.SharedTriggers, "DualSense: right Z/Rz, triggers Rx/Ry");
        var xb = HidAxisMap.Choose(new[] { A(0x30), A(0x31), A(0x33), A(0x34), A(0x32) });
        Assert.True(xb.RX!.Value.Usage == 0x33 && xb.SharedTriggers && xb.LT!.Value.Usage == 0x32, "Xbox over HID: right Rx/Ry, shared Z");
        var none = HidAxisMap.Choose(new[] { A(0x39) });
        Assert.True(!none.HasSticks, "hat only: no sticks");
    }

    public static void Hid_ValueCapsAndNormalize()
    {
        var caps = new byte[72 * 2];
        // X: not a range, 8 bits, 0..255
        BinaryPrimitives.WriteUInt16LittleEndian(caps.AsSpan(0), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(caps.AsSpan(18), 8);
        BinaryPrimitives.WriteInt32LittleEndian(caps.AsSpan(40), 0);
        BinaryPrimitives.WriteInt32LittleEndian(caps.AsSpan(44), 255);
        BinaryPrimitives.WriteUInt16LittleEndian(caps.AsSpan(56), 0x30);
        // Rx..Ry as a range, 16 bits signed −32768..32767
        BinaryPrimitives.WriteUInt16LittleEndian(caps.AsSpan(72), 1);
        caps[72 + 12] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(caps.AsSpan(72 + 18), 16);
        BinaryPrimitives.WriteInt32LittleEndian(caps.AsSpan(72 + 40), -32768);
        BinaryPrimitives.WriteInt32LittleEndian(caps.AsSpan(72 + 44), 32767);
        BinaryPrimitives.WriteUInt16LittleEndian(caps.AsSpan(72 + 56), 0x33);
        BinaryPrimitives.WriteUInt16LittleEndian(caps.AsSpan(72 + 58), 0x34);
        var axes = HidGamepadDecoder.ParseValueCaps(caps, 2);
        Assert.True(axes.Count == 3 && axes[1].Usage == 0x33 && axes[2].Usage == 0x34, "range expanded");
        Assert.Near(HidGamepadDecoder.Normalize(128, axes[0]), 0.004, 0.01, "8-bit centre");
        Assert.Near(HidGamepadDecoder.Normalize(0xFFFF, axes[1]), 0, 0.001, "−1 as 16-bit signed is the centre");
        Assert.Near(HidGamepadDecoder.Normalize(0x8000, axes[1]), -1, 0.001, "−32768 is the minimum");
    }

    public static void Histogram_BinsInPeriods()
    {
        var src = Steady(1000, 3);
        var list = src.Where((_, i) => i % 100 != 50).ToList(); // a few 2T gaps
        var r = DeliveryAnalyzer.Analyze(list, F);
        var bins = new int[61];
        for (int i = 1; i < r.IntervalUs.Length; i++)
        {
            if (r.Classes[i] == IntervalClass.Batched) continue;
            bins[Math.Clamp((int)Math.Floor(r.IntervalUs[i] / r.PeriodUs / 0.05), 0, 60)]++;
        }
        Assert.True(bins[20] + bins[19] > 2900 && bins[40] + bins[39] >= 25, "1T peak and 2T gaps");
    }

    public static void Chinese_EveryTextTranslatedWithSamePlaceholders()
    {
        var zh = L.Chinese;
        var rx = new System.Text.RegularExpressions.Regex(@"\{\d+(:[^}]*)?\}");
        var missing = new List<string>();
        var mismatched = new List<string>();
        foreach (var (key, v) in L.All)
        {
            if (!zh.TryGetValue(key, out var z) || string.IsNullOrWhiteSpace(z)) { missing.Add(key); continue; }
            var pe = rx.Matches(v.En).Select(m => m.Value).OrderBy(x => x).ToList();
            var pz = rx.Matches(z).Select(m => m.Value).OrderBy(x => x).ToList();
            if (!pe.SequenceEqual(pz)) mismatched.Add($"{key}: [{string.Join(",", pe)}] vs [{string.Join(",", pz)}]");
        }
        Assert.True(missing.Count == 0, "no Chinese for: " + string.Join(", ", missing.Take(10)));
        Assert.True(mismatched.Count == 0, "placeholders differ: " + string.Join("; ", mismatched.Take(5)));
        Assert.True(zh.Keys.All(k => L.All.Any(kv => kv.Key == k)), "Chinese has keys that do not exist");
    }

    public static void Chinese_HelpKeepsMarkupAndStepCount()
    {
        foreach (var page in new[] { "delivery", "dpi", "accel", "track", "clicks", "keyboard", "pad", "devices", "history", "system" })
        {
            L.Current = Lang.En; string en = L.T($"help.{page}.body");
            L.Current = Lang.Zh; string zh = L.T($"help.{page}.body");
            int Count(string t, Func<string, bool> f) => t.Split('\n').Select(l => l.TrimEnd('\r')).Count(f);
            Assert.True(Count(en, l => l.StartsWith("## ")) == Count(zh, l => l.StartsWith("## ")), $"{page}: headings");
            Assert.True(Count(en, l => l.StartsWith("• ")) == Count(zh, l => l.StartsWith("• ")), $"{page}: terms");
            foreach (var t in new[] { en, zh })
                Assert.True(t.Split('\n').Where(l => l.StartsWith("• ")).All(l => l.Contains(" — ")), $"{page}: every term needs \" — \" so it is shown bold");
            Assert.True(Count(en, l => l.Length > 2 && char.IsDigit(l[0]) && l[1] == '.') == Count(zh, l => l.Length > 2 && char.IsDigit(l[0]) && l[1] == '.'), $"{page}: steps");
        }
        L.Current = Lang.En;
    }

    public static void Help_EveryPageHasGuideAndGlossary()
    {
        foreach (var page in new[] { "delivery", "dpi", "accel", "track", "clicks", "keyboard", "pad", "devices", "history", "system" })
            foreach (var lang in new[] { Lang.Ru, Lang.En, Lang.Zh })
            {
                L.Current = lang;
                string sum = L.T($"help.{page}.sum"), body = L.T($"help.{page}.body");
                Assert.True(!sum.StartsWith("[") && !body.StartsWith("["), $"help for {page} missing ({lang})");
                Assert.True(body.Contains("## ") && body.Contains("• "), $"help for {page} has no headings or terms ({lang})");
                if (page is not ("devices" or "system")) Assert.True(body.Split('\n').Any(l => l.StartsWith("1. ")), $"help for {page} has no steps ({lang})");
            }
    }

    public static void Localization_AnalysisNotesAllExist()
    {
        // Run every analyzer on data that produces as many different notes as possible and format them.
        var notes = new List<Note>();
        notes.AddRange(DeliveryAnalyzer.Analyze(Steady(1000, 5), F).Notes);
        notes.AddRange(DeliveryAnalyzer.Analyze(Steady(1000, 0.5), F).Notes);
        notes.AddRange(SensorAnalyzer.MeasureDpi(new List<MotionReport>(), F, 10).Notes);
        notes.AddRange(SensorAnalyzer.MeasureAcceleration(new List<MotionReport>(), F, 800).Notes);
        notes.AddRange(SensorAnalyzer.MeasureTracking(new List<MotionReport>(), F, 0).Notes);
        notes.AddRange(GamepadAnalyzer.Idle(new List<PadState>()).Notes);
        notes.AddRange(GamepadAnalyzer.Range(new List<PadState>()).Notes);
        notes.AddRange(KeyboardAnalyzer.Analyze(new List<(SwitchEvent, bool)>(), F).Notes);
        foreach (var lang in new[] { Lang.Ru, Lang.En, Lang.Zh })
        {
            L.Current = lang;
            foreach (var n in notes)
            {
                string s = L.Format(n);
                Assert.True(!s.StartsWith("[") && !s.Contains("{0"), $"bad text for {n.Key}: {s}");
            }
        }
    }

    public static void Export_JsonHasNoSeriesAndCsvHasRows()
    {
        var r = DeliveryAnalyzer.Analyze(Steady(1000, 3), F);
        var h = new ExportHeader("InputProbe", "0.1.0", "mouse-delivery", DateTimeOffset.UnixEpoch, "Test mouse", "046D:C547", "Usb", "Windows");
        string json = ResultExporter.ToJson(h, r);
        Assert.True(json.Contains("\"NominalHz\": 1000") && !json.Contains("IntervalUs"), "json");
        string csv = ResultExporter.DeliveryCsv(r);
        Assert.True(csv.Split('\n').Length > 2999, "csv rows");
    }
}
