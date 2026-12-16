using InputProbe.App.Ui;
using InputProbe.Core.Analysis;
using InputProbe.Core.Capture;
using InputProbe.Core.Export;
using InputProbe.Core.History;
using InputProbe.Core.Localization;

namespace InputProbe.App.Pages;

/// <summary>
/// Controllers. Source is either an XInput slot (sees virtual pads from Steam Input / DS4Windows too, gives stick
/// positions) or a HID controller via Raw Input (the physical device, timing only).
/// </summary>
public sealed class GamepadPage : PageBase
{
    private enum Test { Delivery, Idle, Range, Buttons }
    private sealed record Source(int Slot, IntPtr Hid); // Slot ≥ 0: XInput, else HID handle

    private readonly ComboBox _source = UiKit.Combo(360), _repeat = UiKit.Combo(210);
    private readonly Label _lRepeat = UiKit.Text();
    private int _recParts = 1;
    private HostProbe? _probe; // watches the PC itself during a Delivery run
    private readonly Label _lSource = UiKit.Text();
    private readonly Button _bDelivery, _bIdle, _bRange, _bButtons, _save, _report;
    private readonly List<SwitchEvent> _btn = new();
    private int _lastButtons = -1;
    private readonly HelpPanel _howto = new("help.pad.sum", "help.pad.body");
    private readonly Label _status = UiKit.Text("", UiKit.Medium);
    private readonly PadView _pad = new() { Dock = DockStyle.Top, Height = 230 };
    private readonly Label _headline = UiKit.Text("", UiKit.Big);
    private readonly Label _detail = UiKit.Wrap("", UiKit.Base, UiKit.Muted);
    private readonly NotesView _notes = new() { Height = 0, Dock = DockStyle.Top };
    private readonly IntervalChart _chart = new() { Height = 220, Dock = DockStyle.Top };
    private readonly TileGrid _tiles = new();

    private RecState _state;
    private Test _test;
    private Source? _recSource;
    private long _recStart;
    private double _recSeconds;
    private readonly List<TimedReport> _reports = new();
    private readonly List<PadState> _states = new();
    private readonly List<XInputSample> _samples = new();
    private object? _result;
    private Test _resultTest;
    private string _resultLabel = "";
    private bool[] _lastConnected = new bool[4];
    private long _lastSample;
    private PadState _hidState;
    private bool _hasHidState;
    private MotionStartDetector _starter = new(1);

    public GamepadPage(AppServices s) : base(s)
    {
        _bDelivery = UiKit.Primary("", (_, _) => StartOrStop(Test.Delivery));
        _bIdle = UiKit.Primary("", (_, _) => StartOrStop(Test.Idle));
        _bRange = UiKit.Primary("", (_, _) => StartOrStop(Test.Range));
        _bButtons = UiKit.Primary("", (_, _) => StartOrStop(Test.Buttons));
        _save = UiKit.Button("", (_, _) => Save());
        _report = ReportButton(() => CopyReport(CurrentRun(), _status));

        Stack(
            Card(UiKit.Row(_lSource, _source, _lRepeat, _repeat), UiKit.Row(_bDelivery, _bIdle, _bRange, _bButtons, _save, _report), _howto),
            Card(UiKit.Row(_status), _pad, UiKit.Row(_headline), _tiles, UiKit.Row(_detail), _notes),
            Card(_chart));

        S.DevicesChanged += FillSources;
        _source.SelectedIndexChanged += (_, _) => { _hasHidState = false; if (_state == RecState.Idle && _result == null) Render(); };
        ApplyLanguage();
    }

    public override string TitleKey => "tab.gamepad";

    public override void ApplyLanguage()
    {
        _lSource.Text = L.T("gp.source");
        _lRepeat.Text = L.T("dl.repeat");
        int keepRepeat = Math.Max(0, _repeat.SelectedIndex);
        _repeat.Items.Clear();
        _repeat.Items.Add(new Choice(L.T("dl.repeat.1"), 1));
        _repeat.Items.Add(new Choice(L.T("dl.repeat.3"), 3));
        _repeat.SelectedIndex = keepRepeat;
        _save.Text = L.T("ui.save");
        _report.Text = L.T("ui.report");
        _howto.ApplyLanguage();
        FillSources();
        UpdateButtons();
        Render();
    }

    private void FillSources()
    {
        var keep = _source.SelectedItem as Choice;
        _source.BeginUpdate();
        _source.Items.Clear();
        for (int slot = 0; slot < 4; slot++)
        {
            bool on = S.Poller.IsConnected(slot);
            _source.Items.Add(new Choice(L.F("gp.source.xinput", slot + 1, L.T(on ? "gp.connected" : "gp.disconnected")), new Source(slot, IntPtr.Zero)));
        }
        foreach (var d in S.Devices.Where(d => d.IsGameController))
            _source.Items.Add(new Choice(L.F("gp.source.hid", d.Display), new Source(-1, d.Handle)));
        int idx = -1;
        for (int i = 0; i < _source.Items.Count; i++)
            if (keep != null && Equals(((Choice)_source.Items[i]!).Value, keep.Value)) idx = i;
        if (idx < 0) idx = Enumerable.Range(0, 4).FirstOrDefault(i => S.Poller.IsConnected(i));
        _source.SelectedIndex = Math.Min(idx, _source.Items.Count - 1);
        _source.EndUpdate();
    }

    private Source? Current => (_source.SelectedItem as Choice)?.Value as Source;

    private string HidNote()
    {
        if (Current is not { Slot: < 0 } src) return "";
        var dec = S.HidDecoder(src.Hid);
        return dec is { Map.HasSticks: true } ? L.F("gp.hid.sticks", dec.Describe()) : L.T("gp.hid.nosticks");
    }

    public override void OnShown() => S.Poller.Enabled = true;

    public override void OnHidden()
    {
        if (_state != RecState.Idle) { _state = RecState.Idle; _status.Text = L.T("ui.tab.left"); }
        _probe?.Dispose(); _probe = null;
        S.Poller.Recording = false;
        S.Poller.Precise = false;
        S.Poller.Enabled = false;
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        bool idle = _state == RecState.Idle;
        // While a test runs, its own button becomes Stop and the other two wait.
        _bDelivery.Text = !idle && _test == Test.Delivery ? L.T("ui.stop") : L.T("gp.test.delivery");
        _bIdle.Text = !idle && _test == Test.Idle ? L.T("ui.stop") : L.T("gp.test.idle");
        _bRange.Text = !idle && _test == Test.Range ? L.T("ui.stop") : L.T("gp.test.range");
        _bButtons.Text = !idle && _test == Test.Buttons ? L.T("ui.stop") : L.T("gp.test.buttons");
        _bDelivery.Enabled = idle || _test == Test.Delivery;
        _bIdle.Enabled = idle || _test == Test.Idle;
        _bRange.Enabled = idle || _test == Test.Range;
        _bButtons.Enabled = idle || _test == Test.Buttons;
        _source.Enabled = _repeat.Enabled = idle;
        _save.Enabled = idle && _result != null;
        _report.Enabled = _save.Enabled;
        if (idle && _result == null && !_status.Text.Contains(':')) _status.Text = L.T("ui.ready");
    }

    private void StartOrStop(Test test)
    {
        if (_state == RecState.Idle) { Start(test); return; }
        if (_state == RecState.Recording) { Finish(); return; }
        // Still waiting for the first movement: nothing was measured, so just cancel.
        _state = RecState.Idle;
        S.Poller.Recording = false;
        S.Poller.Precise = false;
        _status.Text = L.T("ui.nothing");
        _status.ForeColor = UiKit.Muted;
        UpdateButtons();
    }

    private void Start(Test test)
    {
        var src = Current;
        if (src == null) return;
        if (test == Test.Buttons && src.Slot < 0 && S.HidDecoder(src.Hid) == null)
        { _status.Text = L.T("gp.hid.nosticks"); _status.ForeColor = UiKit.Warn; return; }
        if (test is Test.Idle or Test.Range && src.Slot < 0 && S.HidDecoder(src.Hid) is not { Map.HasSticks: true })
        { _status.Text = L.T("gp.hid.nosticks"); _status.ForeColor = UiKit.Warn; return; }
        _test = test;
        _recSource = src;
        _reports.Clear(); _states.Clear(); _samples.Clear(); _starter = new MotionStartDetector(S.Freq);
        _btn.Clear();
        // Start from the buttons as they are now, so the first press is a change, not the baseline.
        _lastButtons = src.Slot >= 0 ? S.Poller.Latest(src.Slot).Buttons : _hasHidState ? _hidState.Buttons : 0;
        MarkCaptureStart();
        // Delivery can be repeated (one recording three times as long, analysed in three parts) and watches the PC.
        _recParts = test == Test.Delivery && _repeat.SelectedItem is Choice { Value: int parts } && parts > 1 ? parts : 1;
        _recSeconds = test switch { Test.Range => 15, Test.Buttons => 20, _ => 10 * _recParts };
        _probe?.Dispose();
        _probe = test == Test.Delivery ? new HostProbe() : null;
        _pad.SetRange(null, null);
        if (src.Slot >= 0)
        {
            var drop = new List<XInputSample>();
            S.Poller.Drain(drop); // discard anything older than this run
            S.Poller.Precise = test is Test.Delivery or Test.Buttons; // button timing needs the fast poll too
            S.Poller.Recording = true;
        }
        // Delivery waits for the first report so the hands-on start is not counted as a gap.
        _state = test == Test.Delivery ? RecState.Waiting : RecState.Recording;
        _recStart = Now;
        _status.ForeColor = UiKit.Accent;
        _status.Text = test == Test.Delivery ? L.T("ui.waiting.move") : L.F("ui.recording", _recSeconds, 0);
        UpdateButtons();
    }

    public override void OnEvents(List<InputEvent> events)
    {
        var src = _state != RecState.Idle ? _recSource : Current;
        if (src == null || src.Slot >= 0) return;
        var dec = S.HidDecoder(src.Hid);
        foreach (var e in events)
        {
            if (e.Kind != InputKind.Hid || e.Device != src.Hid) continue;
            // Sticks of a HID pad come from its own reports (DualSense, Switch Pro, generic pads).
            if (dec != null && e.HidData != null && dec.Decode(e.HidData) is { } st)
            {
                _hidState = st;
                _hasHidState = true;
                if (_state == RecState.Recording && _test != Test.Delivery) _states.Add(st);
                if (_state == RecState.Recording && _test == Test.Buttons) FeedButtons(e.Ticks, st.Buttons);
            }
            if (_state == RecState.Idle || _test != Test.Delivery) continue;
            if (_state == RecState.Waiting) { if (!_starter.Feed(e.Ticks)) continue; _state = RecState.Recording; _recStart = e.Ticks; }
            _reports.Add(new TimedReport(e.Ticks, e.Batched, -1));
        }
    }

    public override void OnTick()
    {
        // Device list for XInput changes without a Windows notification; refresh when a slot's state flips.
        var now = Enumerable.Range(0, 4).Select(S.Poller.IsConnected).ToArray();
        if (!now.SequenceEqual(_lastConnected)) { _lastConnected = now; if (_state == RecState.Idle) FillSources(); }

        var src = _state != RecState.Idle ? _recSource : Current;
        if (src != null && src.Slot >= 0 && S.Poller.IsConnected(src.Slot))
        {
            _pad.HasState = true;
            _pad.GenericButtons = false;
            _pad.SetState(S.Poller.Latest(src.Slot));
        }
        else if (src != null && src.Slot < 0 && _hasHidState)
        {
            _pad.HasState = true;
            _pad.GenericButtons = true;
            _pad.SetState(_hidState);
        }
        else if (_pad.HasState) { _pad.HasState = false; _pad.Invalidate(); }

        if (_state == RecState.Idle || _recSource == null) return;

        if (_recSource.Slot >= 0)
        {
            int before = _samples.Count;
            S.Poller.Drain(_samples);
            for (int i = before; i < _samples.Count; i++)
            {
                if (_samples[i].Slot != _recSource.Slot) continue;
                if (_state == RecState.Waiting) { if (!_starter.Feed(_samples[i].Ticks)) continue; _state = RecState.Recording; _recStart = _samples[i].Ticks; }
                if (_samples[i].Ticks >= _recStart) _reports.Add(new TimedReport(_samples[i].Ticks, false, -1));
                _states.Add(_samples[i].State);
                if (_test == Test.Buttons && _state == RecState.Recording) FeedButtons(_samples[i].Ticks, _samples[i].State.Buttons);
            }
            // Idle/range also sample the current state at ~60 Hz: a pad at rest sends no new packets.
            if (_test != Test.Delivery && Now - _lastSample > S.Freq / 60)
            {
                _lastSample = Now;
                _states.Add(S.Poller.Latest(_recSource.Slot));
            }
        }
        else if (_test != Test.Delivery && _hasHidState && Now - _lastSample > S.Freq / 60)
        {
            _lastSample = Now; // some HID pads also stop reporting at rest
            _states.Add(_hidState);
        }

        if (_state == RecState.Recording)
        {
            double left = _recSeconds - Seconds(Now - _recStart);
            if (left <= 0) { Finish(); return; }
            _status.Text = L.F("ui.recording", left, _test switch { Test.Delivery => _reports.Count, Test.Buttons => _btn.Count, _ => _states.Count });
        }
        else if (Seconds(Now - _recStart) > 20) Finish(); // nothing arrived
    }

    private void Finish()
    {
        _state = RecState.Idle;
        S.Poller.Recording = false;
        S.Poller.Precise = false;
        _resultTest = _test;
        _resultLabel = (_source.SelectedItem as Choice)?.Text ?? "";
        bool xinput = _recSource?.Slot >= 0;
        var probe = _probe;
        _probe = null;
        probe?.Dispose();
        _result = _test switch
        {
            Test.Delivery => _reports.Count < 3 ? null : DeliveryOf(_reports.ToList(), probe),
            Test.Idle => GamepadAnalyzer.Idle(_states.ToList()),
            Test.Buttons => SwitchAnalyzer.Analyze(_btn.ToList(), S.Freq, SwitchAnalyzer.DefaultChatterMs, "padbtn"),
            _ => GamepadAnalyzer.Range(_states.ToList()),
        };
        if (_result is DeliveryResult d && xinput) d.Notes.Insert(0, Note.Of(NoteLevel.Info, "gp.xinput.note"));
        if (_result is SwitchResult b && xinput && b.Switches.Any(s => s.Chatter > 0)) b.Notes.Add(Note.Of(NoteLevel.Info, "gp.btn.xinput"));
        if (!xinput) AddCaptureNotes(_result switch { DeliveryResult x => x.Notes, IdleResult x => x.Notes, RangeResult x => x.Notes, _ => null });
        _status.Text = _result == null ? L.T("ui.nothing") : L.T("ui.done");
        _status.ForeColor = UiKit.Muted;
        UpdateButtons();
        Render();
        if (_result != null && _result is not DeliveryResult { Status: DeliveryStatus.Invalid }) SaveToHistory(CurrentRun(), _status);
    }

    /// <summary>Delivery of the run: repeated in parts if asked, then matched against the PC's pauses.</summary>
    private DeliveryResult DeliveryOf(List<TimedReport> reports, HostProbe? probe)
    {
        long first = reports.Min(r => r.Ticks);
        DeliveryResult d;
        if (_recParts > 1 && DeliveryRepeat.Analyze(reports, S.Freq, _recParts, 0, motionAware: false) is { } rep) { d = rep.Result; first = rep.FirstTicks; }
        else d = DeliveryAnalyzer.Analyze(reports, S.Freq, 0, motionAware: false);
        if (probe is { Available: true } && d.Status != DeliveryStatus.Invalid)
        {
            long last = first + (long)(d.DurationS * S.Freq);
            HostLoad.Apply(d, first, probe.Stalls().Where(s => s.End >= first && s.Start <= last).ToList(), S.Freq);
        }
        return d;
    }

    private void Render()
    {
        _chart.SetData(null);
        _tiles.Show(_result == null ? Array.Empty<Metric>() : Summary.For(_result), m =>
            m.Name is "Missed slots" or "Ghost presses" && m.Value > 0 ? UiKit.Warn : null);
        switch (_result)
        {
            case DeliveryResult d:
                bool invalid = d.Status == DeliveryStatus.Invalid;
                _headline.Text = invalid ? L.T("dl.score.invalid") : L.F("dl.score", d.Score);
                _headline.ForeColor = invalid ? UiKit.Muted : UiKit.ForScore(d.Score);
                _detail.Text = L.F("dl.rate", d.NominalHz, L.T("dl.rate.detected"), d.AverageHz, d.DeliveredPct) + "\r\n" +
                    L.F("dl.metrics", d.MedianUs, d.IqrUs, d.P01Us, d.P99Us, d.P999Us, d.MaxUs, d.Gaps, d.MissedSlots, d.SlowGaps, d.BatchedPct, d.LongestGapUs / 1000, d.LongestGapAtS);
                _notes.Show(d.Notes, d.StatusKey == null ? null : L.T(d.StatusKey), invalid ? NoteLevel.Problem : NoteLevel.Warning);
                if (!invalid) _chart.SetData(d);
                break;
            case IdleResult i:
                _headline.Text = L.T("gp.test.idle");
                _headline.ForeColor = i.Notes.Any(n => n.Level == NoteLevel.Problem) ? UiKit.Bad : UiKit.Good;
                _detail.Text = L.F("gp.idle", i.Left.OffsetPct, i.Left.NoisePct, i.Right.OffsetPct, i.Right.NoisePct);
                _notes.Show(i.Notes);
                break;
            case RangeResult r:
                _headline.Text = L.T("gp.test.range");
                _headline.ForeColor = r.Notes.Any(n => n.Level == NoteLevel.Warning) ? UiKit.Warn : UiKit.Good;
                _detail.Text = L.F("gp.range", r.Left.OuterPct, r.Left.CircularityErrPct, r.Right.OuterPct, r.Right.CircularityErrPct, r.LeftTriggerMax, r.RightTriggerMax);
                _notes.Show(r.Notes);
                _pad.SetRange(r.Left.BinRadius, r.Right.BinRadius);
                break;
            case SwitchResult sw:
                int chatter = sw.Switches.Sum(s => s.Chatter);
                _headline.Text = L.T("gp.test.buttons");
                _headline.ForeColor = chatter > 0 ? UiKit.Bad : sw.TotalPresses > 0 ? UiKit.Good : UiKit.Muted;
                _detail.Text = string.Join("  ·  ", sw.Switches.Select(s =>
                    $"{ButtonName(s.Id)}: {s.Presses}" + (s.Chatter > 0 ? $" ({L.F("gp.btn.chatter", s.Chatter)})" : "")));
                _notes.Show(sw.Notes);
                break;
            default:
                _headline.Text = "";
                _detail.Text = S.Devices.Any(d => d.IsGameController) || Enumerable.Range(0, 4).Any(S.Poller.IsConnected) ? HidNote() : L.T("gp.none");
                _notes.Clear();
                break;
        }
    }

    private string TestId => _resultTest switch
    {
        Test.Delivery => "controller-delivery", Test.Idle => "controller-idle", Test.Buttons => "controller-buttons", _ => "controller-range",
    };

    /// <summary>Records each button that changed between two states as a press or release.</summary>
    private void FeedButtons(long ticks, ushort buttons)
    {
        if (_lastButtons >= 0)
        {
            int changed = buttons ^ _lastButtons;
            for (int bit = 0; bit < 16; bit++)
                if ((changed & (1 << bit)) != 0) _btn.Add(new SwitchEvent(ticks, bit, (buttons & (1 << bit)) != 0));
        }
        _lastButtons = buttons;
    }

    private static readonly string[] XInputButtons = { "D-pad ↑", "D-pad ↓", "D-pad ←", "D-pad →", "Start", "Back", "L3", "R3", "LB", "RB", "Guide", "?", "A", "B", "X", "Y" };

    private string ButtonName(int bit) => _recSource is { Slot: >= 0 } && bit < XInputButtons.Length ? XInputButtons[bit] : $"Button {bit + 1}";

    private (ExportHeader, object)? CurrentRun()
    {
        if (_result == null) return null;
        DeviceInfo? dev = _recSource is { Slot: < 0 } ? S.Find(_recSource.Hid) : null;
        return (S.Header(TestId, dev, _resultLabel), _result);
    }

    private void Save()
    {
        if (_result == null) return;
        string test = TestId;
        string json = ResultExporter.ToJson(CurrentRun()!.Value.Item1, _result);
        string? csv = _result is DeliveryResult d ? ResultExporter.DeliveryCsv(d) : null;
        var path = UiKit.SaveDialog(this, test, json, csv);
        if (path != null) _status.Text = L.F("ui.saved", path);
    }
}
