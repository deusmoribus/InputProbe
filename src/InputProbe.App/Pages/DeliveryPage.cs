using InputProbe.App.Ui;
using InputProbe.Core.Analysis;
using InputProbe.Core.Capture;
using InputProbe.Core.Export;
using InputProbe.Core.Localization;

namespace InputProbe.App.Pages;

/// <summary>Mouse Delivery: how evenly a moving mouse's reports reach Windows.</summary>
public sealed class DeliveryPage : PageBase
{
    private readonly ComboBox _device = UiKit.Combo(330), _duration = UiKit.Combo(110), _target = UiKit.Combo(110);
    private readonly Label _lDevice = UiKit.Text(), _lDuration = UiKit.Text(), _lTarget = UiKit.Text();
    private readonly Button _start, _save, _report;
    private readonly Label _live = UiKit.Text("", UiKit.Bold, UiKit.Accent);
    private readonly HelpPanel _howto = new("help.delivery.sum", "help.delivery.body");
    private readonly Label _status = UiKit.Text("", UiKit.Medium);
    private readonly Label _score = UiKit.Text("", UiKit.Big);
    private readonly Label _rate = UiKit.Text("", UiKit.Medium);
    private readonly Label _metrics = UiKit.Wrap("", UiKit.Base, UiKit.Muted);
    private readonly NotesView _notes = new() { Height = 120, Dock = DockStyle.Top };
    private readonly Label _chartCaption = UiKit.Wrap();
    private readonly IntervalChart _chart = new() { Height = 260, Dock = DockStyle.Top };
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

    public DeliveryPage(AppServices s) : base(s)
    {
        _start = UiKit.Button("", (_, _) => StartStop());
        _save = UiKit.Button("", (_, _) => Save());
        _save.Enabled = false;
        _report = ReportButton(() => CopyReport(Current(), _status));

        // Docked top-to-bottom: add in reverse order.
        Controls.Add(_hist);
        Controls.Add(UiKit.Row(_histCaption));
        Controls.Add(_chart);
        Controls.Add(UiKit.Row(_chartCaption));
        Controls.Add(_notes);
        Controls.Add(UiKit.Row(_metrics));
        Controls.Add(UiKit.Row(_rate));
        Controls.Add(UiKit.Row(_score));
        Controls.Add(UiKit.Row(_status));
        Controls.Add(_howto);
        Controls.Add(UiKit.Row(_lDevice, _device, _lDuration, _duration, _lTarget, _target, _start, _save, _report, _live));

        S.DevicesChanged += () => FillDevices(_device, d => d.Kind == InputKind.Mouse);
        ApplyLanguage();
    }

    public override string TitleKey => "tab.delivery";

    public override void ApplyLanguage()
    {
        _lDevice.Text = L.T("ui.device");
        _lDuration.Text = L.T("ui.duration");
        _lTarget.Text = L.T("dl.target");
        _save.Text = L.T("ui.save");
        _report.Text = L.T("ui.report");
        _howto.ApplyLanguage();
        _chartCaption.Text = L.T("dl.chart") + " " + L.T("dl.zoom");
        _histCaption.Text = L.T("dl.hist");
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
        _device.Enabled = _duration.Enabled = _target.Enabled = _state == RecState.Idle;
        _save.Enabled = _state == RecState.Idle && _result != null && _result.Status != DeliveryStatus.Invalid;
        _report.Enabled = _save.Enabled;
        if (_state == RecState.Idle && _result == null) _status.Text = L.T("ui.ready");
    }

    private void StartStop()
    {
        if (_state != RecState.Idle) { Finish(); return; }
        _rec.Clear();
        _starters.Clear();
        _recDevice = Selected<IntPtr>(_device);
        _recSeconds = Selected<int>(_duration);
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
    }

    private void Finish()
    {
        var was = _state;
        _state = RecState.Idle;
        if (was == RecState.Waiting || _rec.Count == 0) { _status.Text = L.T("ui.nothing"); UpdateButtons(); return; }
        var reports = _rec.Select(e => new TimedReport(e.Ticks, e.Batched, Math.Abs(e.Dx) + Math.Abs(e.Dy))).ToList();
        _result = DeliveryAnalyzer.Analyze(reports, S.Freq, Selected<int>(_target), motionAware: true);
        _resultDevice = S.Find(_recDevice);
        _status.Text = L.T("ui.done") + "  " + S.NameOf(_recDevice);
        _status.ForeColor = UiKit.Muted;
        UpdateButtons();
        Render();
        if (_result.Status != DeliveryStatus.Invalid) SaveToHistory(Current(), _status);
    }

    private void Render()
    {
        var r = _result;
        if (r == null) { _score.Text = ""; _rate.Text = ""; _metrics.Text = ""; _notes.Clear(); _chart.SetData(null); _hist.SetData(null); return; }
        bool invalid = r.Status == DeliveryStatus.Invalid;
        _score.Text = invalid ? L.T("dl.score.invalid") : L.F("dl.score", r.Score);
        _score.ForeColor = invalid ? UiKit.Muted : r.Status == DeliveryStatus.Limited ? UiKit.Warn : UiKit.ForScore(r.Score);
        _rate.Text = L.F("dl.rate", r.NominalHz, L.T(r.NominalFromUser ? "dl.rate.user" : "dl.rate.detected"), r.AverageHz, r.DeliveredPct);
        _metrics.Text = L.F("dl.metrics", r.MedianUs, r.IqrUs, r.P01Us, r.P99Us, r.P999Us, r.MaxUs,
            r.Gaps, r.MissedSlots, r.SlowGaps, r.BatchedPct, r.LongestGapUs / 1000, r.LongestGapAtS);
        _notes.Show(r.Notes, r.StatusKey == null ? null : L.T(r.StatusKey), invalid ? NoteLevel.Problem : NoteLevel.Warning);
        _chart.SetData(invalid ? null : r);
        _hist.SetData(invalid ? null : r);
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
