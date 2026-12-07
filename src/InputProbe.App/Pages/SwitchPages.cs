using InputProbe.App.Ui;
using InputProbe.Core.Analysis;
using InputProbe.Core.Capture;
using InputProbe.Core.Export;
using InputProbe.Core.History;
using InputProbe.Core.Localization;

namespace InputProbe.App.Pages;

/// <summary>Mouse buttons: chatter (double-clicking), press lengths, clicks per second.</summary>
public sealed class ClicksPage : PageBase
{
    private readonly ComboBox _duration = UiKit.Combo(120);
    private readonly Label _lDuration = UiKit.Text(), _lThreshold = UiKit.Text();
    private readonly NumericUpDown _threshold = new() { Minimum = 5, Maximum = 120, Value = 30, Width = 60 };
    private readonly Button _start, _save, _report;
    private readonly HelpPanel _howto = new("help.clicks.sum", "help.clicks.body");
    private readonly Label _status = UiKit.Text("", UiKit.Medium);
    private readonly Label _summary = UiKit.Text("", UiKit.Big);
    private readonly Panel _area = new() { Dock = DockStyle.Top, Height = 140, BackColor = Theme.P.Info, BorderStyle = BorderStyle.None };
    private readonly Label _areaText = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = UiKit.Medium, ForeColor = UiKit.Muted };
    private readonly ListView _table = UiKit.Table(("ck.col.button", 130), ("ck.col.presses", 80), ("ck.col.hold", 200), ("ck.col.gap", 110), ("ck.col.chatter", 80), ("ck.col.short", 80));
    private readonly NotesView _notes = new() { Height = 0, Dock = DockStyle.Top };
    private readonly TileGrid _tiles = new();

    private RecState _state;
    private long _recStart;
    private double _recSeconds;
    private readonly List<SwitchEvent> _rec = new();
    private SwitchResult? _result;
    private IntPtr _clickDevice;
    private long _lastLive;
    private IntPtr _lastLeftDownDevice;
    private readonly List<WheelEvent> _wheel = new();
    private long _lastLeftDownTicks;

    public ClicksPage(AppServices s) : base(s)
    {
        _start = UiKit.Primary("", (_, _) => StartStop(byMouse: true));
        _save = UiKit.Button("", (_, _) => Save());
        _report = ReportButton(() => CopyReport(Current(), _status));
        _area.Controls.Add(_areaText);
        _area.Padding = new Padding(2);
        _area.Paint += (_, e) =>
        {
            _area.BackColor = Theme.P.Info;
            using var pen = new Pen(Theme.P.Accent, 1.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
            e.Graphics.DrawRectangle(pen, 1, 1, _area.Width - 3, _area.Height - 3);
        };
        _area.Resize += (_, _) => _area.Invalidate();
        _table.Dock = DockStyle.Top;
        _table.Height = 160;

        Stack(
            Card(UiKit.Row(_lDuration, _duration, _lThreshold, _threshold), UiKit.Row(_start, _save, _report), _howto),
            Card(UiKit.Row(_status), _area),
            Card(_tiles, _table, _notes));
        ApplyLanguage();
    }

    public override string TitleKey => "tab.clicks";

    public override void ApplyLanguage()
    {
        _lDuration.Text = L.T("ui.duration");
        _lThreshold.Text = L.T("ui.threshold");
        _save.Text = L.T("ui.save");
        _report.Text = L.T("ui.report");
        _howto.ApplyLanguage();
        _areaText.Text = L.T("ck.area");
        UiKit.Localize(_table);
        FillDurations(_duration, new[] { 10, 20, 30 }, manual: true, defaultIndex: 1);
        UpdateButtons();
        Render();
    }

    private void UpdateButtons()
    {
        _start.Text = _state == RecState.Idle ? L.T("ui.start") : L.T("ui.stop");
        _duration.Enabled = _threshold.Enabled = _state == RecState.Idle;
        _save.Enabled = _state == RecState.Idle && _result != null && _result.TotalPresses > 0;
        _report.Enabled = _save.Enabled;
        if (_state == RecState.Idle && _result == null) _status.Text = L.T("ui.ready");
    }

    /// <summary>Space starts and stops the test, so it can end without a click on Stop.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Space) { StartStop(byMouse: false); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void StartStop(bool byMouse)
    {
        if (_state != RecState.Idle) { Finish(manual: true, byMouse); return; }
        _rec.Clear();
        _wheel.Clear();
        _result = null;
        _clickDevice = IntPtr.Zero;
        _lastLeftDownDevice = IntPtr.Zero;
        MarkCaptureStart();
        _recSeconds = Selected<int>(_duration);
        _recStart = Now;
        _state = RecState.Recording;
        _status.ForeColor = UiKit.Accent;
        UpdateButtons();
    }

    public override void OnEvents(List<InputEvent> events)
    {
        if (_state != RecState.Recording) return;
        foreach (var e in events)
        {
            if (e.Kind != InputKind.Mouse || e.Device == IntPtr.Zero || e.ButtonFlags == 0) continue;
            if (e.Ticks < _recStart) continue;
            // Which mouse pressed the left button last, before filtering: tells whether Stop was clicked with it.
            if ((e.ButtonFlags & RawMouseButtons.LeftDown) != 0) { _lastLeftDownDevice = e.Device; _lastLeftDownTicks = e.Ticks; }
            // One mouse per run: the first one clicked. A touchpad or second mouse is ignored.
            if (_clickDevice == IntPtr.Zero) _clickDevice = e.Device;
            else if (e.Device != _clickDevice) continue;
            foreach (var (button, down) in RawMouseButtons.Transitions(e.ButtonFlags))
                _rec.Add(new SwitchEvent(e.Ticks, button, down));
            if ((e.ButtonFlags & RawMouseButtons.Wheel) != 0) _wheel.Add(new WheelEvent(e.Ticks, e.WheelDelta));
        }
    }

    public override void OnTick()
    {
        if (_state != RecState.Recording) return;
        double elapsed = Seconds(Now - _recStart);
        if (_recSeconds > 0 && elapsed >= _recSeconds) { Finish(manual: false); return; }
        _status.Text = _recSeconds > 0 ? L.F("ui.recording", _recSeconds - elapsed, _rec.Count) : L.F("ui.recording.manual", elapsed, _rec.Count);
        if (Now - _lastLive > S.Freq / 4)
        {
            _lastLive = Now;
            _result = Analyze();
            Render();
        }
    }

    public override void OnHidden()
    {
        if (_state != RecState.Idle) { _state = RecState.Idle; _status.Text = L.T("ui.tab.left"); UpdateButtons(); }
    }

    /// <summary>
    /// The click on Stop is not part of the test. Its reports may still be on their way, so they are taken in
    /// first; then only that one press (the last left-button press, if the tested mouse made it within the
    /// last 0.4 s) and what followed it are removed. Fast clicks before it stay.
    /// </summary>
    private void RemoveStopClick()
    {
        var rest = new List<InputEvent>();
        S.Capture.Drain(rest);
        if (rest.Count > 0) { S.Observe(rest); OnEvents(rest); }
        if (_lastLeftDownDevice != _clickDevice || _lastLeftDownTicks < Now - (long)(0.4 * S.Freq)) return;
        int k = _rec.FindLastIndex(e => e.Id == 0 && e.Down);
        if (k < 0) return;
        for (int i = _rec.Count - 1; i >= k; i--) if (_rec[i].Id == 0) _rec.RemoveAt(i);
    }

    private void Finish(bool manual, bool byMouse = false)
    {
        if (manual && byMouse) RemoveStopClick();
        _state = RecState.Idle;
        _result = Analyze();
        AddCaptureNotes(_result.Notes);
        _status.Text = L.T("ui.done");
        _status.ForeColor = UiKit.Muted;
        UpdateButtons();
        Render();
        if (_save.Enabled) SaveToHistory(Current(), _status);
    }

    /// <summary>Buttons and, if it was turned, the wheel: one result with the wheel's findings after the buttons'.</summary>
    private SwitchResult Analyze()
    {
        var r = SwitchAnalyzer.Analyze(_rec, S.Freq, (double)_threshold.Value);
        if (_wheel.Count == 0) return r;
        r.Wheel = WheelAnalyzer.Analyze(_wheel, S.Freq);
        // Only the wheel was used: "no presses" is not a finding then.
        if (r.TotalPresses == 0) r.Notes.RemoveAll(n => n.Key == "click.none");
        r.Notes.AddRange(r.Wheel.Notes);
        return r;
    }

    private void Render()
    {
        _table.BeginUpdate();
        _table.Items.Clear();
        if (_result == null) { _summary.Text = ""; _notes.Clear(); _tiles.Show(Array.Empty<Metric>()); _table.EndUpdate(); return; }
        _tiles.Show(Summary.For(_result), m => m.Name is "Chatter" or "Short presses" && m.Value > 0 ? UiKit.Bad : null);
        _summary.Text = L.F("ck.summary", _result.TotalPresses, _result.MaxPerSecond);
        _summary.ForeColor = _result.Switches.Sum(s => s.Chatter) > 0 ? UiKit.Bad : UiKit.Accent;
        foreach (var s in _result.Switches)
        {
            var item = new ListViewItem(new[]
            {
                L.T("ck.btn." + s.Id), s.Presses.ToString(), $"{UiKit.N(s.MedianHoldMs)} / {UiKit.N(s.MinHoldMs)}",
                UiKit.N(s.MinReleaseToPressMs), s.Chatter.ToString(), s.ShortPresses.ToString(),
            });
            if (s.Chatter > 0) item.ForeColor = UiKit.Bad;
            _table.Items.Add(item);
        }
        if (_result.Wheel is { Events: > 0 } w)
        {
            // The wheel in the same table: notches in the presses column, reversals in the chatter column.
            var item = new ListViewItem(new[]
            {
                L.T("ck.wheel"), UiKit.N(w.Notches, "0"), "—", UiKit.N(w.MinIntervalMs), w.Reversals.ToString(), "—",
            });
            if (w.Reversals > 0) item.ForeColor = UiKit.Bad;
            _table.Items.Add(item);
        }
        _table.EndUpdate();
        _notes.Show(_result.Notes);
    }

    private (ExportHeader, object)? Current() => _result == null ? null : (S.Header("mouse-clicks", S.Find(_clickDevice), "mouse"), _result);

    private void Save()
    {
        if (_result == null) return;
        var path = UiKit.SaveDialog(this, "clicks", ResultExporter.ToJson(Current()!.Value.Item1, _result));
        if (path != null) _status.Text = L.F("ui.saved", path);
    }
}

/// <summary>Keyboard: chatter, rollover and a report-rate estimate. Records only while this window is in front.</summary>
public sealed class KeyboardPage : PageBase
{
    private readonly KeyMatrixView _keys = new();
    private readonly HashSet<IntPtr> _kbDevices = new();
    private readonly ComboBox _duration = UiKit.Combo(120);
    private readonly Label _lDuration = UiKit.Text(), _lThreshold = UiKit.Text();
    private readonly NumericUpDown _threshold = new() { Minimum = 5, Maximum = 120, Value = 30, Width = 60 };
    private readonly Button _start, _save, _report;
    private readonly HelpPanel _howto = new("help.keyboard.sum", "help.keyboard.body");
    private readonly Label _status = UiKit.Text("", UiKit.Medium);
    private readonly TextBox _typeHere = new() { Dock = DockStyle.Top, Height = 70, Multiline = true, Font = UiKit.Medium, ShortcutsEnabled = false, BorderStyle = BorderStyle.FixedSingle };
    private readonly Label _held = UiKit.Text("", UiKit.Bold, UiKit.Accent);
    private readonly Label _summary = UiKit.Text("", UiKit.Big);
    private readonly ListView _table = UiKit.Table(("kb.col.key", 130), ("ck.col.presses", 80), ("ck.col.hold", 200), ("ck.col.gap", 110), ("ck.col.chatter", 80), ("ck.col.short", 80), ("kb.col.repeat", 100));
    private readonly NotesView _notes = new() { Height = 0, Dock = DockStyle.Top };
    private readonly TileGrid _tiles = new();

    private RecState _state;
    private long _recStart;
    private double _recSeconds;
    private readonly List<(SwitchEvent, bool)> _rec = new();
    private readonly HashSet<int> _down = new();
    private KeyboardResult? _result;
    private long _lastLive;

    public KeyboardPage(AppServices s) : base(s)
    {
        _start = UiKit.Primary("", (_, _) => StartStop());
        _save = UiKit.Button("", (_, _) => Save());
        _report = ReportButton(() => CopyReport(Current(), _status));
        _table.Dock = DockStyle.Top;
        _table.Height = 200;

        Stack(
            Card(UiKit.Row(_lDuration, _duration, _lThreshold, _threshold), UiKit.Row(_start, _save, _report), _howto),
            Card(UiKit.Row(_status), _typeHere, UiKit.Row(_held), _keys),
            Card(_tiles, _table, _notes));
        ApplyLanguage();
    }

    public override string TitleKey => "tab.keyboard";

    public override void ApplyLanguage()
    {
        _lDuration.Text = L.T("ui.duration");
        _lThreshold.Text = L.T("ui.threshold");
        _save.Text = L.T("ui.save");
        _report.Text = L.T("ui.report");
        _howto.ApplyLanguage();
        _typeHere.PlaceholderText = L.T("kb.typehere");
        UiKit.Localize(_table);
        FillDurations(_duration, new[] { 15, 30, 60 }, manual: true, defaultIndex: 1);
        UpdateButtons();
        Render();
    }

    private void UpdateButtons()
    {
        _start.Text = _state == RecState.Idle ? L.T("ui.start") : L.T("ui.stop");
        _duration.Enabled = _threshold.Enabled = _state == RecState.Idle;
        _save.Enabled = _state == RecState.Idle && _result != null && _result.Switches.TotalPresses > 0;
        _report.Enabled = _save.Enabled;
        if (_state == RecState.Idle && _result == null) _status.Text = L.T("ui.ready");
    }

    private void StartStop()
    {
        if (_state != RecState.Idle) { Finish(); return; }
        _rec.Clear();
        _down.Clear();
        _kbDevices.Clear();
        _result = null;
        MarkCaptureStart();
        _recSeconds = Selected<int>(_duration);
        _recStart = Now;
        _state = RecState.Recording;
        S.Capture.KeyboardEnabled = true;
        _typeHere.Clear();
        _typeHere.Focus();
        _status.ForeColor = UiKit.Accent;
        UpdateButtons();
    }

    /// <summary>Virtual key, plus 0x10000 for the right-hand variant: the E0 flag (right Ctrl/Alt, arrows…), or for
    /// Shift the right key's scan code 0x36 — both Shifts report VK_SHIFT and neither sets E0.</summary>
    public static int KeyId(in InputEvent e) =>
        e.VKey | ((e.KeyFlags & 2) != 0 || (e.VKey == 0x10 && e.MakeCode == 0x36) ? 0x10000 : 0);

    public static string KeyName(int id)
    {
        var k = (Keys)(id & 0xFFFF);
        string name = k switch
        {
            Keys.ShiftKey => "Shift", Keys.ControlKey => "Ctrl", Keys.Menu => "Alt", Keys.Return => "Enter",
            Keys.Oemcomma => ",", Keys.OemPeriod => ".", Keys.OemMinus => "-", Keys.Oemplus => "=",
            _ => k.ToString(),
        };
        return (id & 0x10000) != 0 && (k is Keys.Return or Keys.ControlKey or Keys.Menu or Keys.ShiftKey) ? name + " (R)" : name;
    }

    public override void OnEvents(List<InputEvent> events)
    {
        if (_state != RecState.Recording) return;
        foreach (var e in events)
        {
            if (e.Kind != InputKind.Keyboard || e.VKey == 0 || e.VKey == 0xFF || e.Ticks < _recStart) continue;
            int id = KeyId(e);
            bool down = !e.IsKeyUp;
            if (e.Device != IntPtr.Zero) _kbDevices.Add(e.Device);
            _rec.Add((new SwitchEvent(e.Ticks, id, down), e.Batched));
            if (down) _down.Add(id); else _down.Remove(id);
        }
        _keys.SetState(_down, _result?.Switches);
    }

    public override void OnTick()
    {
        if (_state != RecState.Recording) return;
        // Keys are recorded only while InputProbe is in front. Once it is not, key releases are not seen and the
        // held keys would stay "down"; stop the test instead of measuring holds that span the switch.
        if (Form.ActiveForm == null || Form.ActiveForm != FindForm()) { Finish(focusLost: true); return; }
        _held.Text = L.F("kb.held", _down.Count == 0 ? "—" : string.Join(" + ", _down.Select(KeyName)));
        double elapsed = Seconds(Now - _recStart);
        if (_recSeconds > 0 && elapsed >= _recSeconds) { Finish(); return; }
        _status.Text = _recSeconds > 0 ? L.F("ui.recording", _recSeconds - elapsed, _rec.Count) : L.F("ui.recording.manual", elapsed, _rec.Count);
        if (Now - _lastLive > S.Freq / 4)
        {
            _lastLive = Now;
            _result = KeyboardAnalyzer.Analyze(_rec, S.Freq, (double)_threshold.Value);
            Render();
        }
    }

    public override void OnHidden()
    {
        S.Capture.KeyboardEnabled = false;
        if (_state != RecState.Idle) { _state = RecState.Idle; _status.Text = L.T("ui.tab.left"); UpdateButtons(); }
    }

    private void Finish(bool focusLost = false)
    {
        _state = RecState.Idle;
        S.Capture.KeyboardEnabled = false;
        _held.Text = "";
        if (focusLost)
        {
            // A press whose release was never seen has no hold time: drop each held key's last press.
            foreach (int id in _down)
            {
                int k = _rec.FindLastIndex(e => e.Item1.Id == id && e.Item1.Down);
                if (k >= 0) _rec.RemoveAt(k);
            }
            _down.Clear();
        }
        _result = KeyboardAnalyzer.Analyze(_rec, S.Freq, (double)_threshold.Value);
        AddCaptureNotes(_result.Notes);
        _status.Text = focusLost ? L.T("kb.focus.lost") : L.T("ui.done");
        _status.ForeColor = UiKit.Muted;
        UpdateButtons();
        Render();
        if (_save.Enabled) SaveToHistory(Current(), _status);
    }

    private void Render()
    {
        _table.BeginUpdate();
        _table.Items.Clear();
        _keys.SetState(_down, _result?.Switches);
        if (_result == null) { _summary.Text = ""; _notes.Clear(); _tiles.Show(Array.Empty<Metric>()); _table.EndUpdate(); return; }
        _tiles.Show(Summary.For(_result), m => m.Name is "Chatter" or "Short presses" && m.Value > 0 ? UiKit.Bad : null);
        var sw = _result.Switches;
        _summary.Text = L.F("kb.summary", sw.TotalPresses, sw.MaxSimultaneous, sw.MaxPerSecond);
        _summary.ForeColor = sw.Switches.Sum(s => s.Chatter) > 0 ? UiKit.Bad : UiKit.Accent;
        foreach (var s in sw.Switches.OrderByDescending(s => s.Chatter).ThenByDescending(s => s.Presses))
        {
            var item = new ListViewItem(new[]
            {
                KeyName(s.Id), s.Presses.ToString(), $"{UiKit.N(s.MedianHoldMs)} / {UiKit.N(s.MinHoldMs)}",
                UiKit.N(s.MinReleaseToPressMs), s.Chatter.ToString(), s.ShortPresses.ToString(), s.Repeats.ToString(),
            });
            if (s.Chatter > 0) item.ForeColor = UiKit.Bad;
            _table.Items.Add(item);
        }
        _table.EndUpdate();
        _notes.Show(_result.Notes);
    }

    // The keyboard the run came from, when it was one keyboard (a second one typing makes it "keyboard").
    private (ExportHeader, object)? Current() =>
        _result == null ? null : (S.Header("keyboard", _kbDevices.Count == 1 ? S.Find(_kbDevices.First()) : null, "keyboard"), _result);

    private void Save()
    {
        if (_result == null) return;
        var path = UiKit.SaveDialog(this, "keyboard", ResultExporter.ToJson(Current()!.Value.Item1, _result));
        if (path != null) _status.Text = L.F("ui.saved", path);
    }
}
