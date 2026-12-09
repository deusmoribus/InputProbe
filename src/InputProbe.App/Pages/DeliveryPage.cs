using InputProbe.App.Ui;
using InputProbe.Core.Analysis;
using InputProbe.Core.Capture;
using InputProbe.Core.Export;
using InputProbe.Core.History;
using InputProbe.Core.Localization;

namespace InputProbe.App.Pages;

/// <summary>Mouse Delivery: how evenly a moving mouse's reports reach Windows.</summary>
public sealed class DeliveryPage : PageBase
{
    private readonly ComboBox _device = UiKit.Combo(330), _duration = UiKit.Combo(110), _target = UiKit.Combo(110), _repeat = UiKit.Combo(210);
    private readonly Label _lRepeat = UiKit.Text();
    private int _recParts = 1;
    private readonly Label _lDevice = UiKit.Text(), _lDuration = UiKit.Text(), _lTarget = UiKit.Text();
    private readonly Button _start, _save, _report;
    private readonly Label _live = UiKit.Text("", UiKit.Bold, UiKit.Accent);
    private readonly HelpPanel _howto = new("help.delivery.sum", "help.delivery.body");
    private readonly Label _status = UiKit.Text("", UiKit.Medium);
    private readonly NotesView _notes = new() { Height = 0, Dock = DockStyle.Top };
    private readonly Label _chartCaption = UiKit.Wrap();
    private readonly IntervalChart _chart = new() { Height = 280, Dock = DockStyle.Top };
    private readonly ScoreRing _ring = new();
    private readonly TileGrid _tiles = new();
    private readonly Label _histCaption = UiKit.Wrap();
    private readonly HistogramChart _hist = new() { Height = 170, Dock = DockStyle.Top };

    private RecState _state;
    private IntPtr _recDevice;
    private long _recStart;
    private double _recSeconds;
    private readonly List<InputEvent> _rec = new();
    private readonly Dictionary<IntPtr, MotionStartDetector> _starters = new();
    private DeliveryResult? _result;
    private DeviceInfo? _resultDevice;
    private HostProbe? _probe; // watches the PC itself while a run records

    // ---------- Wake-up: rest, then a sharp move; how the reports resume ----------
    private enum WakeState { Off, Quiet, Armed, Recording }
    private readonly Button _wakeStart, _wakeSave, _wakeReport;
    private readonly ComboBox _wakeIdle = UiKit.Combo(90);
    private readonly Label _lWake = UiKit.Wrap(), _lWakeIdle = UiKit.Text();
    private readonly Label _wakeStatus = UiKit.Text("", UiKit.Medium);
    private readonly TileGrid _wakeTiles = new();
    private readonly NotesView _wakeNotes = new() { Height = 0, Dock = DockStyle.Top };
    private WakeState _wake;
    private IntPtr _wakeDevice;
    private long _wakeQuietSince, _wakeAt;
    private readonly List<TimedReport> _wakeRec = new();
    private WakeResult? _wakeResult;
    private DeviceInfo? _wakeResultDevice;

    public DeliveryPage(AppServices s) : base(s)
    {
        _start = UiKit.Primary("", (_, _) => StartStop());
        _save = UiKit.Button("", (_, _) => Save());
        _save.Enabled = false;
        _report = ReportButton(() => CopyReport(Current(), _status));
        _wakeStart = UiKit.Button("", (_, _) => WakeStartStop());
        _wakeSave = UiKit.Button("", (_, _) => WakeSave());
        _wakeReport = ReportButton(() => CopyReport(WakeCurrent(), _wakeStatus));

        // Docked top-to-bottom: add in reverse order.
        // Result: the score ring on the left, the numbers as tiles on the right.
        var result = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, RowCount = 1, Dock = DockStyle.Top };
        result.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        result.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _tiles.Dock = DockStyle.Fill;
        result.Controls.Add(_ring, 0, 0);
        result.Controls.Add(_tiles, 1, 0);

        Stack(
            Card(UiKit.Row(_lDevice, _device, _lDuration, _duration, _lTarget, _target), UiKit.Row(_lRepeat, _repeat), UiKit.Row(_start, _save, _report, _live), _howto),
            Card(UiKit.Row(_status), result, _notes),
            Card(UiKit.Row(_chartCaption), _chart, UiKit.Row(_histCaption), _hist),
            Card(UiKit.Row(_lWake), UiKit.Row(_lWakeIdle, _wakeIdle, _wakeStart, _wakeSave, _wakeReport), UiKit.Row(_wakeStatus), _wakeTiles, _wakeNotes));

        S.DevicesChanged += () => FillDevices(_device, d => d.Kind == InputKind.Mouse);
        ApplyLanguage();
    }

    public override string TitleKey => "tab.delivery";

    public override void ApplyLanguage()
    {
        _lDevice.Text = L.T("ui.device");
        _lDuration.Text = L.T("ui.duration");
        _lTarget.Text = L.T("dl.target");
        _lRepeat.Text = L.T("dl.repeat");
        int keepRepeat = Math.Max(0, _repeat.SelectedIndex);
        _repeat.Items.Clear();
        _repeat.Items.Add(new Choice(L.T("dl.repeat.1"), 1));
        _repeat.Items.Add(new Choice(L.T("dl.repeat.3"), 3));
        _repeat.SelectedIndex = keepRepeat;
        _save.Text = L.T("ui.save");
        _report.Text = L.T("ui.report");
        _howto.ApplyLanguage();
        _chartCaption.Text = L.T("dl.chart") + " " + L.T("dl.zoom");
        _histCaption.Text = L.T("dl.hist");
        _lWake.Text = L.T("wake.about");
        _lWakeIdle.Text = L.T("wake.idle");
        _wakeSave.Text = L.T("ui.save");
        _wakeReport.Text = L.T("ui.report");
        FillDurations(_wakeIdle, new[] { 5, 10, 30, 60 }, manual: false, defaultIndex: 1);
        RenderWake();
        FillDevices(_device, d => d.Kind == InputKind.Mouse);
        FillDurations(_duration, new[] { 5, 10, 20, 30 }, manual: false, defaultIndex: 1);
        int keep = Math.Max(0, _target.SelectedIndex);
        _target.Items.Clear();
        _target.Items.Add(new Choice(L.T("dl.target.auto"), 0));
        foreach (var hz in Stats.StandardRates) _target.Items.Add(new Choice($"{hz} Hz", hz));
        _target.SelectedIndex = keep;
        UpdateButtons();
        Render();
    }

    private void UpdateButtons()
    {
        _start.Text = _state == RecState.Idle ? L.T("ui.start") : L.T("ui.stop");
        _start.Enabled = _wake == WakeState.Off;
        _wakeStart.Text = _wake == WakeState.Off ? L.T("wake.start") : L.T("ui.stop");
        _wakeStart.Enabled = _state == RecState.Idle;
        _wakeIdle.Enabled = _wake == WakeState.Off;
        _wakeReport.Enabled = _wakeSave.Enabled = _wake == WakeState.Off && _wakeResult != null;
        _duration.Enabled = _target.Enabled = _state == RecState.Idle;
        _device.Enabled = _state == RecState.Idle && _wake == WakeState.Off; // Wake-up uses the selected mouse too
        _repeat.Enabled = _state == RecState.Idle;
        _save.Enabled = _state == RecState.Idle && _result != null && _result.Status != DeliveryStatus.Invalid;
        if (_preview) _save.Enabled = false;
        _report.Enabled = _save.Enabled;
        if (_state == RecState.Idle && _result == null) _status.Text = L.T("ui.ready");
    }

    private void StartStop()
    {
        if (_state != RecState.Idle) { Finish(); return; }
        _rec.Clear();
        MarkCaptureStart();
        _probe?.Dispose();
        _probe = new HostProbe();
        _starters.Clear();
        _preview = false;
        _recDevice = Selected<IntPtr>(_device);
        // Repeats: one recording three times as long, cut into three parts afterwards (DeliveryRepeat).
        _recParts = Selected<int>(_repeat) is int parts && parts > 1 ? parts : 1;
        _recSeconds = Selected<int>(_duration) * _recParts;
        _state = RecState.Waiting;
        _status.Text = L.T("ui.waiting.move");
        _status.ForeColor = UiKit.Accent;
        UpdateButtons();
    }

    public override void OnEvents(List<InputEvent> events)
    {
        if (_wake != WakeState.Off) { WakeEvents(events); return; }
        if (_state == RecState.Idle) return;
        foreach (var e in events)
        {
            if (e.Kind != InputKind.Mouse || e.Device == IntPtr.Zero || e.Absolute) continue;
            if (_state == RecState.Waiting)
            {
                if (!e.HasMotion) continue;
                if (_recDevice != IntPtr.Zero && e.Device != _recDevice) continue;
                // Start only once this mouse has moved continuously for 0.2 s (one detector per mouse in Auto mode).
                if (!_starters.TryGetValue(e.Device, out var starter)) _starters[e.Device] = starter = new MotionStartDetector(S.Freq);
                if (!starter.Feed(e.Ticks)) continue;
                _recDevice = e.Device;
                _recStart = e.Ticks;
                _state = RecState.Recording;
            }
            if (e.Device != _recDevice) continue;
            if (e.Ticks - _recStart > _recSeconds * S.Freq) { Finish(); return; }
            _rec.Add(e);
        }
    }

    public override void OnTick()
    {
        IntPtr shown = _state != RecState.Idle && _recDevice != IntPtr.Zero ? _recDevice : (Selected<IntPtr>(_device) is var h && h != IntPtr.Zero ? h : S.LastMovedMouse);
        _live.Text = shown == IntPtr.Zero ? "" : L.F("ui.live.rate", S.LiveRate(shown));
        if (_wake != WakeState.Off) { WakeTick(); return; }
        if (_state == RecState.Recording)
        {
            double left = _recSeconds - Seconds(Now - _recStart);
            if (left <= 0) { Finish(); return; }
            _status.Text = L.F("ui.recording", left, _rec.Count);
        }
    }

    public override void OnHidden()
    {
        if (_state != RecState.Idle) { _state = RecState.Idle; _rec.Clear(); _status.Text = L.T("ui.tab.left"); UpdateButtons(); }
        _probe?.Dispose(); _probe = null;
        if (_wake != WakeState.Off) { _wake = WakeState.Off; _wakeStatus.Text = L.T("ui.tab.left"); UpdateButtons(); }
    }

    private void WakeStartStop()
    {
        if (_wake != WakeState.Off) { _wake = WakeState.Off; _wakeStatus.Text = L.T("ui.nothing"); _wakeStatus.ForeColor = UiKit.Muted; UpdateButtons(); return; }
        _wakeDevice = Selected<IntPtr>(_device);
        _wakeQuietSince = Now;
        _wakeRec.Clear();
        MarkCaptureStart();
        _wake = WakeState.Quiet;
        _wakeStatus.ForeColor = UiKit.Accent;
        UpdateButtons();
        WakeTick();
    }

    private bool IsWakeMouse(in InputEvent e) =>
        e.Kind == InputKind.Mouse && e.Device != IntPtr.Zero && !e.Absolute && (_wakeDevice == IntPtr.Zero || e.Device == _wakeDevice);

    private void WakeEvents(List<InputEvent> events)
    {
        foreach (var e in events)
        {
            if (!IsWakeMouse(e)) continue;
            switch (_wake)
            {
                case WakeState.Quiet:
                    _wakeQuietSince = e.Ticks; // moved too soon: the rest starts again
                    break;
                case WakeState.Armed:
                    if (!e.HasMotion) continue;
                    _wakeDevice = e.Device;
                    _wakeAt = e.Ticks;
                    _wake = WakeState.Recording;
                    _wakeRec.Add(new TimedReport(e.Ticks, e.Batched, Math.Abs(e.Dx) + Math.Abs(e.Dy)));
                    break;
                case WakeState.Recording:
                    if (e.Device != _wakeDevice) continue;
                    if (e.Ticks - _wakeAt > 0.6 * S.Freq) { WakeFinish(); return; }
                    _wakeRec.Add(new TimedReport(e.Ticks, e.Batched, Math.Abs(e.Dx) + Math.Abs(e.Dy)));
                    break;
            }
        }
    }

    private void WakeTick()
    {
        double need = Selected<int>(_wakeIdle);
        switch (_wake)
        {
            case WakeState.Quiet:
                double left = need - Seconds(Now - _wakeQuietSince);
                if (left <= 0) { _wake = WakeState.Armed; _wakeStatus.Text = L.T("wake.go"); _wakeStatus.ForeColor = UiKit.Good; }
                else _wakeStatus.Text = L.F("wake.quiet", left);
                break;
            case WakeState.Recording:
                if (Now - _wakeAt > 1.0 * S.Freq) WakeFinish(); // the mouse stopped early
                break;
        }
    }

    private void WakeFinish()
    {
        _wake = WakeState.Off;
        _wakeResult = WakeAnalyzer.Analyze(_wakeRec.ToList(), S.Freq, Seconds(_wakeAt - _wakeQuietSince));
        AddCaptureNotes(_wakeResult.Notes);
        _wakeResultDevice = S.Find(_wakeDevice);
        _wakeStatus.Text = L.T("ui.done") + "  " + S.NameOf(_wakeDevice);
        _wakeStatus.ForeColor = UiKit.Muted;
        UpdateButtons();
        RenderWake();
        if (_wakeResult.ReportsFirst100Ms > 0) SaveToHistory(WakeCurrent(), _wakeStatus);
    }

    private void RenderWake()
    {
        if (_wakeResult == null) { _wakeTiles.Show(Array.Empty<Metric>()); _wakeNotes.Clear(); return; }
        _wakeTiles.Show(Summary.For(_wakeResult), m => m.Name == "Settle time" && m.Value > 25 ? UiKit.Warn : null);
        _wakeNotes.Show(_wakeResult.Notes);
    }

    private void WakeSave()
    {
        if (WakeCurrent() is not { } c) return;
        var path = UiKit.SaveDialog(this, "mouse-wakeup", ResultExporter.ToJson(c.Item1, c.Item2));
        if (path != null) _wakeStatus.Text = L.F("ui.saved", path);
    }

    private (ExportHeader, object)? WakeCurrent() => _wakeResult == null ? null : (S.Header("mouse-wakeup", _wakeResultDevice), _wakeResult);

    private void Finish()
    {
        var was = _state;
        _state = RecState.Idle;
        var probe = _probe;
        _probe = null;
        probe?.Dispose();
        if (was == RecState.Waiting || _rec.Count == 0) { _status.Text = L.T("ui.nothing"); UpdateButtons(); return; }
        var reports = _rec.Select(e => new TimedReport(e.Ticks, e.Batched, Math.Abs(e.Dx) + Math.Abs(e.Dy))).ToList();
        long first = reports.Min(r => r.Ticks), last = reports.Max(r => r.Ticks);
        var repeated = _recParts > 1 ? DeliveryRepeat.Analyze(reports, S.Freq, _recParts, Selected<int>(_target)) : null;
        if (repeated is { } rep)
        {
            // The part with the median score is shown; the PC pauses are matched against that part.
            _result = rep.Result;
            first = rep.FirstTicks;
            last = first + (long)(_result.DurationS * S.Freq);
        }
        else _result = DeliveryAnalyzer.Analyze(reports, S.Freq, Selected<int>(_target), motionAware: true);
        AddCaptureNotes(_result.Notes);
        if (probe is { Available: true } && _result.Status != DeliveryStatus.Invalid)
        {
            HostLoad.Apply(_result, first, probe.Stalls().Where(s => s.End >= first && s.Start <= last).ToList(), S.Freq);
        }
        _resultDevice = S.Find(_recDevice);
        AddHubNote(_result, _resultDevice);
        _status.Text = L.T("ui.done") + "  " + S.NameOf(_recDevice);
        _status.ForeColor = UiKit.Muted;
        UpdateButtons();
        Render();
        if (_result.Status != DeliveryStatus.Invalid) SaveToHistory(Current(), _status);
    }

    /// <summary>Gaps or batching through a USB hub (a monitor's, the case front panel's): say so, since a port on
    /// the motherboard is the first thing to try. Only when there was a problem, and only for this one device.</summary>
    private static void AddHubNote(DeliveryResult r, Core.Capture.DeviceInfo? device)
    {
        if (device == null || r.Status == DeliveryStatus.Invalid || (r.Gaps == 0 && r.BatchedPct <= 2)) return;
        try
        {
            Core.SystemInfo.UsbTree.Build(new[] { device }, out var paths);
            if (paths.FirstOrDefault() is { ExternalHubs: > 0 } p) r.Notes.Add(Note.Of(NoteLevel.Info, "delivery.info.usbhub", p.ExternalHubs));
        }
        catch { /* the USB map is optional */ }
    }

    private void Render()
    {
        var r = _result;
        if (r == null)
        {
            _ring.Set(null);
            _tiles.Show(Array.Empty<Metric>());
            _notes.Clear();
            _chart.SetData(null);
            _hist.SetData(null);
            return;
        }
        bool invalid = r.Status == DeliveryStatus.Invalid;
        _ring.Set(invalid ? null : r.Score);
        // Every headline number except the score (shown in the ring); problems are coloured.
        _tiles.Show(Summary.For(r).Where(m => m.Name != "Delivery score"), m => m.Name switch
        {
            "Missed slots" when m.Value > 0 => UiKit.Warn,
            "Delivered slots" when m.Value < 99.5 => UiKit.Warn,
            "Batched" when m.Value > 5 => UiKit.Warn,
            _ => null,
        });
        _notes.Show(r.Notes, r.StatusKey == null ? null : L.T(r.StatusKey), invalid ? NoteLevel.Problem : NoteLevel.Warning);
        _chart.SetData(invalid ? null : r);
        _hist.SetData(invalid ? null : r);
    }

    private bool _preview;

    /// <summary>
    /// Developer preview (command line --preview): a synthetic 1000 Hz run with a few gaps and one stall, to check
    /// the result layout without a mouse. Clearly labelled, never saved to History, cannot be saved or reported.
    /// </summary>
    public void ShowPreview()
    {
        long f = S.Freq;
        var rnd = new Random(7);
        var reports = new List<TimedReport>();
        for (int i = 0; i < 10_000; i++)
        {
            if (i % 997 == 500 || (i >= 6200 && i < 6214)) continue; // rare gaps and one 15 ms stall
            double us = i * 1000 + (rnd.NextDouble() - 0.5) * 60 + (i % 1300 == 650 ? 700 : 0); // and a few late-but-not-lost reports
            reports.Add(new TimedReport((long)(us * f / 1e6), i % 1500 == 3, 12));
        }
        _result = DeliveryAnalyzer.Analyze(reports, f);
        _resultDevice = null;
        _preview = true;
        _status.Text = "Preview — synthetic data, not a measurement.";
        _status.ForeColor = UiKit.Warn;
        UpdateButtons();
        Render();
    }

    private (ExportHeader, object)? Current() => _result == null ? null : (S.Header("mouse-delivery", _resultDevice), _result);

    private void Save()
    {
        if (_result == null) return;
        var h = S.Header("mouse-delivery", _resultDevice);
        var path = UiKit.SaveDialog(this, "mouse-delivery", ResultExporter.ToJson(h, _result), ResultExporter.DeliveryCsv(_result));
        if (path != null) _status.Text = L.F("ui.saved", path);
    }
}
