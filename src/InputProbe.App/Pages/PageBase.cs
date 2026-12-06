using System.Diagnostics;
using InputProbe.App.Ui;
using InputProbe.Core.Analysis;
using InputProbe.Core.Capture;
using InputProbe.Core.Export;
using InputProbe.Core.Localization;

namespace InputProbe.App.Pages;

public abstract class PageBase : UserControl
{
    protected readonly AppServices S;

    protected PageBase(AppServices services)
    {
        S = services;
        Dock = DockStyle.Fill;
        Font = UiKit.Base;
        Padding = new Padding(18, 16, 18, 16);
        AutoScroll = true;
        BackColor = Theme.P.Surface;
    }

    public abstract string TitleKey { get; }
    public virtual void OnEvents(List<InputEvent> events) { }
    public virtual void OnTick() { }
    public virtual void OnShown() { }
    public virtual void OnHidden() { }
    public abstract void ApplyLanguage();

    private long _droppedMark, _bufferErrorMark;

    /// <summary>Remembers the capture's loss counters when a run starts.</summary>
    protected void MarkCaptureStart()
    {
        _droppedMark = S.Capture.DroppedEvents;
        _bufferErrorMark = S.Capture.BufferErrors;
    }

    /// <summary>Puts a note first if the capture lost reports, or received some late, during the run.</summary>
    protected void AddCaptureNotes(List<Note>? notes)
    {
        if (notes == null) return;
        long late = S.Capture.BufferErrors - _bufferErrorMark;
        long dropped = S.Capture.DroppedEvents - _droppedMark;
        if (late > 0) notes.Insert(0, Note.Of(NoteLevel.Warning, "capture.late", late));
        if (dropped > 0) notes.Insert(0, Note.Of(NoteLevel.Problem, "capture.dropped", dropped));
    }

    /// <summary>Copies a Markdown report of the current result to the clipboard.</summary>
    protected void CopyReport((ExportHeader Header, object Result)? current, Label status)
    {
        if (current is not { } c) return;
        try { Clipboard.SetText(MarkdownReport.Build(c.Header, c.Result)); status.Text = L.T("ui.report.copied"); }
        catch (Exception ex) { status.Text = ex.Message; }
    }

    /// <summary>Saves a finished run to History (if on) and says so in the status line.</summary>
    protected void SaveToHistory((ExportHeader Header, object Result)? current, Label status)
    {
        if (current is { } c && S.Record(c.Header, c.Result)) status.Text += "  " + L.T("ui.history.saved");
    }

    protected static Button ReportButton(Action click)
    {
        var b = UiKit.Button("", (_, _) => click());
        return b;
    }

    /// <summary>Lays out sections top to bottom with a gap between them.</summary>
    protected void Stack(params Control[] topToBottom)
    {
        for (int i = topToBottom.Length - 1; i >= 0; i--)
        {
            topToBottom[i].Dock = DockStyle.Top;
            Controls.Add(topToBottom[i]);
            if (i > 0) Controls.Add(new Spacer());
        }
    }

    protected static Card Card(params Control[] children) => new Card().With(children);

    /// <summary>Keeps the scroll position when a control gets focus (WinForms would jump to it).</summary>
    protected override Point ScrollToControl(Control activeControl) => AutoScrollPosition;

    protected long Now => Stopwatch.GetTimestamp();
    protected double Seconds(long ticks) => ticks / (double)S.Freq;

    /// <summary>Fills a device picker with "Auto" and the devices of one kind, keeping the selection.</summary>
    protected void FillDevices(ComboBox combo, Func<DeviceInfo, bool> filter, bool withAuto = true)
    {
        var selected = (combo.SelectedItem as Choice)?.Value;
        combo.BeginUpdate();
        combo.Items.Clear();
        if (withAuto) combo.Items.Add(new Choice(L.T("ui.device.auto"), IntPtr.Zero));
        foreach (var d in S.Devices.Where(filter)) combo.Items.Add(new Choice(d.Display, d.Handle));
        int idx = 0;
        for (int i = 0; i < combo.Items.Count; i++) if (Equals(((Choice)combo.Items[i]!).Value, selected)) idx = i;
        if (combo.Items.Count > 0) combo.SelectedIndex = idx;
        combo.EndUpdate();
    }

    protected static void FillDurations(ComboBox combo, int[] seconds, bool manual, int defaultIndex)
    {
        int keep = combo.SelectedIndex >= 0 ? combo.SelectedIndex : defaultIndex;
        combo.Items.Clear();
        foreach (var s in seconds) combo.Items.Add(new Choice(L.F("ui.seconds", s), s));
        if (manual) combo.Items.Add(new Choice(L.T("ui.manual"), 0));
        combo.SelectedIndex = Math.Min(keep, combo.Items.Count - 1);
    }

    protected static T? Selected<T>(ComboBox combo) => combo.SelectedItem is Choice c && c.Value is T v ? v : default;
}

/// <summary>A combo box item: shown text and an attached value.</summary>
public sealed record Choice(string Text, object Value)
{
    public override string ToString() => Text;
}

public enum RecState { Idle, Waiting, Recording }
