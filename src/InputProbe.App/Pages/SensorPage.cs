using InputProbe.App.Ui;
using InputProbe.Core.Analysis;
using InputProbe.Core.Capture;
using InputProbe.Core.Export;
using InputProbe.Core.History;
using InputProbe.Core.Localization;

namespace InputProbe.App.Pages;

/// <summary>True DPI, acceleration, straightness, peak speed and tracking losses.</summary>
public sealed class SensorPage : PageBase
{
    private enum Mode { Dpi, Accel, Track }

    private readonly ComboBox _device = UiKit.Combo(330), _mode = UiKit.Combo(200);
    private readonly Label _lDevice = UiKit.Text(), _lMode = UiKit.Text(), _lDistance = UiKit.Text(), _lClaimed = UiKit.Text();
    private readonly NumericUpDown _distance = new() { Minimum = 1, Maximum = 100, Value = 10, DecimalPlaces = 1, Increment = 0.5m, Width = 70 };
    private readonly NumericUpDown _claimed = new() { Minimum = 0, Maximum = 64000, Value = 0, Increment = 50, Width = 80 };
    private readonly Button _start, _save, _report;
    private readonly HelpPanel _howto = new("help.dpi.sum", "help.dpi.body");
    private readonly Label _status = UiKit.Text("", UiKit.Medium);
    private readonly Label _headline = UiKit.Text("", UiKit.Big);
    private readonly NotesView _notes = new() { Height = 0, Dock = DockStyle.Top };
    private readonly TileGrid _tiles = new();
    private readonly SplitContainer _split = new() { Dock = DockStyle.Top, Height = 300, SplitterDistance = 520 };
    private readonly PathChart _paths = new() { Dock = DockStyle.Fill };
    private readonly ListView _strokes = UiKit.Table(("sn.col.n", 64), ("sn.col.counts", 90), ("sn.col.value", 120), ("sn.col.angle", 70), ("sn.col.time", 80));

    private RecState _state;
    private IntPtr _recDevice;
    private readonly List<MotionReport> _rec = new();
    private long _recStart;
    private double _lastCpi;      // last True DPI of a mouse without VID:PID, this session only
    private double _resultCpi;
    private object? _result;
    private Mode _resultMode;
    private DeviceInfo? _resultDevice;
    private bool _startByMouse, _stopByMouse;

    public SensorPage(AppServices s) : base(s)
    {
        _start = UiKit.Primary("", (_, _) => StartStop(keyboard: false));
        _save = UiKit.Button("", (_, _) => Save());
        _report = ReportButton(() => CopyReport(Current(), _status));
        _strokes.Dock = DockStyle.Fill;
        _split.Panel1.Controls.Add(_paths);
        _split.Panel2.Controls.Add(_strokes);
        _split.FixedPanel = FixedPanel.Panel2; // the table keeps its width, the path view takes the rest
        _split.SizeChanged += (_, _) => { if (_split.Width > 600) _split.SplitterDistance = _split.Width - 430; };
        _mode.SelectedIndexChanged += (_, _) => { ShowHelp(); _lDistance.Visible = _distance.Visible = CurrentMode != Mode.Track; };

        Stack(
            Card(UiKit.Row(_lDevice, _device, _lMode, _mode), UiKit.Row(_lDistance, _distance, _lClaimed, _claimed), UiKit.Row(_start, _save, _report), _howto),
            Card(UiKit.Row(_status), UiKit.Row(_headline), _tiles, _notes),
            Card(_split));

        S.DevicesChanged += () => FillDevices(_device, d => d.Kind == InputKind.Mouse);
        ApplyLanguage();
    }

    public override string TitleKey => "tab.sensor";
    private Mode CurrentMode => Selected<Mode>(_mode);

    private void ShowHelp()
    {
        string k = CurrentMode switch { Mode.Dpi => "dpi", Mode.Accel => "accel", _ => "track" };
        _howto.SetKeys($"help.{k}.sum", $"help.{k}.body");
    }

    public override void ApplyLanguage()
    {
        _lDevice.Text = L.T("ui.device");
        _lMode.Text = L.T("sn.mode");
        _lDistance.Text = L.T("sn.distance");
        _lClaimed.Text = L.T("sn.claimed");
        _save.Text = L.T("ui.save");
        _report.Text = L.T("ui.report");
        int keep = Math.Max(0, _mode.SelectedIndex);
        _mode.Items.Clear();
        _mode.Items.Add(new Choice(L.T("sn.mode.dpi"), Mode.Dpi));
        _mode.Items.Add(new Choice(L.T("sn.mode.accel"), Mode.Accel));
        _mode.Items.Add(new Choice(L.T("sn.mode.track"), Mode.Track));
        _mode.SelectedIndex = keep;
        ShowHelp();
        UiKit.Localize(_strokes);
        FillDevices(_device, d => d.Kind == InputKind.Mouse);
        UpdateButtons();
        Render();
    }

    private void UpdateButtons()
    {
        _start.Text = _state == RecState.Idle ? L.T("ui.start") : L.T("ui.stop");
        _device.Enabled = _mode.Enabled = _distance.Enabled = _claimed.Enabled = _state == RecState.Idle;
        _save.Enabled = _state == RecState.Idle && _result != null;
        _report.Enabled = _save.Enabled;
        if (_state == RecState.Idle && _result == null) _status.Text = L.T("ui.ready");
    }

    /// <summary>Space starts and stops a sensor test, so the mouse need not travel to the button.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Space) { StartStop(keyboard: true); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void StartStop(bool keyboard)
    {
        if (_state != RecState.Idle) { _stopByMouse = !keyboard; Finish(); return; }
        _startByMouse = !keyboard;
        _rec.Clear();
        MarkCaptureStart();
        _recDevice = Selected<IntPtr>(_device);
        _state = RecState.Waiting;
        _status.Text = L.T("ui.waiting.move");
        _status.ForeColor = UiKit.Accent;
        UpdateButtons();
    }

    public override void OnEvents(List<InputEvent> events)
    {
        if (_state == RecState.Idle) return;
        foreach (var e in events)
        {
            if (e.Kind != InputKind.Mouse || e.Device == IntPtr.Zero || e.Absolute || !e.HasMotion) continue;
            if (_state == RecState.Waiting)
            {
                if (_recDevice != IntPtr.Zero && e.Device != _recDevice) continue;
                _recDevice = e.Device;
                _recStart = e.Ticks;
                _state = RecState.Recording;
            }
            if (e.Device == _recDevice) _rec.Add(new MotionReport(e.Ticks, e.Dx, e.Dy));
        }
    }

    public override void OnTick()
    {
        if (_state == RecState.Recording) _status.Text = L.F("ui.recording.manual", Seconds(Now - _recStart), _rec.Count);
    }

    public override void OnHidden()
    {
        if (_state != RecState.Idle) { _state = RecState.Idle; _rec.Clear(); _status.Text = L.T("ui.tab.left"); UpdateButtons(); }
    }

    private void Finish()
    {
        _state = RecState.Idle;
        _status.ForeColor = UiKit.Muted;
        if (_rec.Count == 0) { _status.Text = L.T("ui.nothing"); UpdateButtons(); return; }
        // Started or stopped with a mouse click: the first movement went from the Start button to the ruler and the
        // last one to the Stop button. Those are not passes, so they are cut at the nearest pause.
        var snapshot = SensorAnalyzer.TrimAtPauses(_rec, _startByMouse, _stopByMouse, S.Freq);
        _resultMode = CurrentMode;
        _resultDevice = S.Find(_recDevice);
        double claimed = (double)_claimed.Value;
        // DPI for speeds: what the user entered, else the True DPI measured earlier for this mouse (kept per VID:PID
        // in settings), else the last one measured in this session. A remembered value is said so in the result.
        string vidPid = _resultDevice?.VidPid ?? "";
        double remembered = AppServices.SavedDpi(vidPid) ?? _lastCpi;
        double cpi = claimed > 0 ? claimed : remembered;
        switch (_resultMode)
        {
            case Mode.Dpi:
                var d = SensorAnalyzer.MeasureDpi(snapshot, S.Freq, (double)_distance.Value, (int)claimed);
                if (d.MeasuredCpi > 0) { _lastCpi = d.MeasuredCpi; AppServices.RememberDpi(vidPid, d.MeasuredCpi); }
                _result = d;
                break;
            case Mode.Accel:
                _result = SensorAnalyzer.MeasureAcceleration(snapshot, S.Freq, cpi);
                break;
            default:
                _result = SensorAnalyzer.MeasureTracking(snapshot, S.Freq, cpi);
                break;
        }
        _resultCpi = _result is DpiResult { MeasuredCpi: > 0 } dr && claimed <= 0 ? dr.MeasuredCpi : cpi;
        if (_resultMode != Mode.Dpi && claimed <= 0 && remembered > 0 && _result is AccelResult or TrackingResult)
            (_result is AccelResult ar ? ar.Notes : ((TrackingResult)_result).Notes).Insert(0, Note.Of(NoteLevel.Info, "sensor.cpi.saved", Math.Round(remembered)));
        AddCaptureNotes(_result switch { DpiResult x => x.Notes, AccelResult x => x.Notes, TrackingResult x => x.Notes, _ => null });
        _status.Text = L.T("ui.done") + "  " + S.NameOf(_recDevice);
        _paths.SetStrokes(StrokesOf(_result).Select(s => new MotionReportsSlice(snapshot, s.Start, s.End)).ToList());
        UpdateButtons();
        Render();
        SaveToHistory(Current(), _status);
    }

    private static List<Stroke> StrokesOf(object? r) => r switch
    {
        DpiResult d => d.Strokes,
        AccelResult a => a.Strokes,
        TrackingResult t => t.Strokes,
        _ => new List<Stroke>(),
    };

    private void Render()
    {
        _strokes.Items.Clear();
        if (_result == null) { _headline.Text = ""; _notes.Clear(); _tiles.Show(Array.Empty<Metric>()); return; }
        _tiles.Show(Summary.For(_result), m => m.Name == "Tracking losses" && m.Value > 0 ? UiKit.Bad : null);
        double cpi = _resultCpi;
        double toMs = cpi > 0 ? 0.0254 / cpi : 0;
        switch (_result)
        {
            case DpiResult d:
                _headline.Text = d.MeasuredCpi > 0 ? L.F("sn.cpi", d.MeasuredCpi, d.SpreadPct) : "—";
                _headline.ForeColor = UiKit.Accent;
                _notes.Show(d.Notes);
                break;
            case AccelResult a:
                _headline.Text = a.Strokes.Count >= 6 ? L.F("sn.accel", a.ChangePct, a.SlowSpeedMs, a.FastSpeedMs) : "—";
                _headline.ForeColor = Math.Abs(a.ChangePct) < 2 ? UiKit.Good : Math.Abs(a.ChangePct) < 5 ? UiKit.Warn : UiKit.Bad;
                _notes.Show(a.Notes);
                break;
            case TrackingResult t:
                string speed = t.PeakSpeedMs > 0 ? $"{UiKit.N(t.PeakSpeedMs, "0.00")} m/s" : $"{UiKit.N(t.PeakSpeedCountsS, "0")} counts/s";
                _headline.Text = t.Strokes.Count > 0 ? L.F("sn.track", speed, t.MedianStraightnessPct, t.Glitches) : "—";
                _headline.ForeColor = t.Glitches == 0 ? UiKit.Good : UiKit.Bad;
                _notes.Show(t.Notes);
                break;
        }
        double inches = (double)_distance.Value / 2.54;
        int n = 1;
        foreach (var s in StrokesOf(_result))
        {
            string value = _result is DpiResult ? UiKit.N(s.NetCounts / inches, "0")
                : toMs > 0 ? $"{UiKit.N(s.AvgSpeed * toMs, "0.00")} m/s" : $"{UiKit.N(s.AvgSpeed, "0")} c/s";
            var item = new ListViewItem(new[] { n++.ToString(), UiKit.N(s.NetCounts, "0"), value, UiKit.N(s.AngleDeg, "0.0") + "°", UiKit.N(s.DurationS, "0.00") });
            if (s.Glitches > 0) item.ForeColor = UiKit.Bad;
            if (s.Excluded) { item.ForeColor = UiKit.Muted; item.Text += " ✗"; }
            _strokes.Items.Add(item);
        }
    }

    private string TestId => _resultMode switch { Mode.Dpi => "sensor-dpi", Mode.Accel => "sensor-acceleration", _ => "sensor-tracking" };

    private (ExportHeader, object)? Current() => _result == null ? null : (S.Header(TestId, _resultDevice), _result);

    private void Save()
    {
        if (_result == null) return;
        string test = _resultMode switch { Mode.Dpi => "sensor-dpi", Mode.Accel => "sensor-acceleration", _ => "sensor-tracking" };
        var path = UiKit.SaveDialog(this, test, ResultExporter.ToJson(S.Header(test, _resultDevice), _result));
        if (path != null) _status.Text = L.F("ui.saved", path);
    }
}
