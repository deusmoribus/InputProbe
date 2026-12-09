using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using InputProbe.App.Ui;
using InputProbe.Core.Analysis;
using InputProbe.Core.Export;
using InputProbe.Core.History;
using InputProbe.Core.Localization;

namespace InputProbe.App.Pages;

/// <summary>Saved runs on this PC, and a metric-by-metric comparison of two of them.</summary>
public sealed class HistoryPage : PageBase
{
    private readonly CheckBox _enabled = new() { AutoSize = true, Font = UiKit.Base, Margin = new Padding(3, 6, 12, 3) };
    private readonly Button _compare, _report, _import, _delete, _clear, _folder;
    private readonly HelpPanel _help = new("help.history.sum", "help.history.body");
    private readonly Label _status = UiKit.Text("", UiKit.Medium);
    private readonly ListView _runs = UiKit.Table(("hist.col.when", 140), ("hist.col.test", 150), ("hist.col.device", 300), ("hist.col.result", 260));
    private readonly Label _summary = UiKit.Text("", UiKit.Bold);
    private readonly ListView _table = UiKit.Table(("hist.col.metric", 190), ("hist.col.a", 130), ("hist.col.b", 130), ("hist.col.delta", 110), ("hist.col.verdict", 110));
    private List<RunRecord> _all = new();
    private readonly Label _histCaption = UiKit.Wrap();
    private readonly HistogramChart _hist = new() { Height = 170, Dock = DockStyle.Top };

    public HistoryPage(AppServices s) : base(s)
    {
        _compare = UiKit.Primary("", (_, _) => ShowSelection());
        _report = UiKit.Button("", (_, _) => Report());
        _import = UiKit.Button("", (_, _) => Import());
        _delete = UiKit.Button("", (_, _) => DeleteSelected());
        _clear = UiKit.Button("", (_, _) => ClearAll());
        _folder = UiKit.Button("", (_, _) => OpenFolder());
        _enabled.Checked = AppServices.HistoryEnabled;
        _enabled.CheckedChanged += (_, _) => { AppServices.HistoryEnabled = _enabled.Checked; AppServices.SaveSettings(); UpdateStatus(); };
        _runs.MultiSelect = true;
        _runs.Dock = DockStyle.Top;
        _runs.Height = 260;
        _runs.SelectedIndexChanged += (_, _) => ShowSelection();
        _table.Dock = DockStyle.Top;
        _table.Height = 300;

        Stack(
            Card(UiKit.Row(_enabled), UiKit.Row(_compare, _report, _import, _delete, _clear, _folder), _help),
            Card(UiKit.Row(_status), _runs),
            Card(UiKit.Row(_summary), _table, UiKit.Row(_histCaption), _hist));
        _hist.Visible = _histCaption.Visible = false;

        S.HistoryChanged += Reload;
        ApplyLanguage();
    }

    public override string TitleKey => "tab.history";

    public override void OnShown() => Reload();

    public override void ApplyLanguage()
    {
        _enabled.Text = L.T("hist.enabled");
        _compare.Text = L.T("hist.compare");
        _report.Text = L.T("ui.report");
        _import.Text = L.T("hist.import");
        _delete.Text = L.T("hist.delete");
        _clear.Text = L.T("hist.clear");
        _folder.Text = L.T("hist.folder");
        _help.ApplyLanguage();
        UiKit.Localize(_runs);
        UiKit.Localize(_table);
        Reload();
    }

    private void Reload()
    {
        _all = S.History.List();
        _runs.BeginUpdate();
        _runs.Items.Clear();
        foreach (var r in _all)
        {
            var item = new ListViewItem(new[]
            {
                r.AtUtc.ToLocalTime().ToString("g", L.Culture), MarkdownReport.TestName(r.Test),
                (string.IsNullOrEmpty(r.VidPid) ? r.Device : $"{r.Device} [{r.VidPid}]") + (r.Imported ? "  · " + L.T("hist.imported") : ""), Headline(r),
            }) { Tag = r };
            if (r.Imported) item.ForeColor = UiKit.Accent;
            _runs.Items.Add(item);
        }
        _runs.EndUpdate();
        UpdateStatus();
        ShowSelection();
    }

    private void UpdateStatus()
    {
        _status.Text = (!AppServices.HistoryEnabled ? L.T("hist.off") : _all.Count == 0 ? L.T("hist.empty") : L.T("hist.pick"))
            + (InputProbe.Core.DataFolder.IsPortable ? "  " + L.T("hist.portable") : "");
        _status.ForeColor = AppServices.HistoryEnabled ? UiKit.Muted : UiKit.Warn;
    }

    private static string Headline(RunRecord r)
    {
        var m = r.Metrics.FirstOrDefault(x => !double.IsNaN(x.Value));
        return m == null ? "" : $"{m.Name}: {Fmt(m, m.Value)}";
    }

    private static string Fmt(Metric m, double v) =>
        double.IsNaN(v) ? "—" : v.ToString(m.Format, L.Culture) + (m.Unit.Length == 0 ? "" : m.Unit.StartsWith('/') ? m.Unit : " " + m.Unit);

    private List<RunRecord> Selected() => _runs.SelectedItems.Cast<ListViewItem>().Select(i => (RunRecord)i.Tag!).ToList();

    private void ShowSelection()
    {
        var sel = Selected().OrderBy(r => r.AtUtc).ToList();
        _compare.Enabled = sel.Count == 2;
        _report.Enabled = sel.Count == 1 || (sel.Count == 2 && sel[0].Test == sel[1].Test);
        _delete.Enabled = sel.Count > 0;
        _clear.Enabled = _all.Count > 0;
        _table.BeginUpdate();
        _table.Items.Clear();
        _summary.Text = "";
        // Two Delivery runs saved with their histograms (0.5 and later): A as an outline over B.
        bool overlay = sel.Count == 2 && sel[0].Test == sel[1].Test && sel[0].Histogram() is { } ha && sel[1].Histogram() is { } hb
            && ha.Length == HistogramChart.Bins + 1 && hb.Length == ha.Length;
        if (overlay) { _hist.SetCompare(sel[0].Histogram()!, sel[1].Histogram()!); _histCaption.Text = L.T("hist.hist"); }
        _hist.Visible = _histCaption.Visible = overlay;
        if (sel.Count == 1)
        {
            foreach (var m in sel[0].Metrics)
                _table.Items.Add(new ListViewItem(new[] { m.Name, Fmt(m, m.Value), "", "", "" }));
        }
        else if (sel.Count == 2)
        {
            var (a, b) = (sel[0], sel[1]);
            if (a.Test != b.Test)
            {
                _summary.Text = L.T("hist.difftest");
                _summary.ForeColor = UiKit.Warn;
            }
            else
            {
                var rows = HistoryStore.Compare(a, b);
                foreach (var r in rows)
                {
                    var metric = a.Get(r.Name)!;
                    string verdict = r.Verdict > 0 ? L.T("hist.better") : r.Verdict < 0 ? L.T("hist.worse") : L.T("hist.same");
                    string delta = double.IsNaN(r.Delta) ? "—" : (r.Delta > 0 ? "+" : "") + r.Delta.ToString(r.Format.Split(';')[0].TrimStart('+'), L.Culture);
                    var item = new ListViewItem(new[] { r.Name, Fmt(metric, r.A), Fmt(metric, r.B), delta, metric.Better == Better.None ? "" : verdict });
                    if (r.Verdict > 0) item.ForeColor = UiKit.Good;
                    if (r.Verdict < 0) item.ForeColor = UiKit.Bad;
                    _table.Items.Add(item);
                }
                int better = rows.Count(r => r.Verdict > 0), worse = rows.Count(r => r.Verdict < 0);
                int same = rows.Count(r => r.Verdict == 0 && a.Get(r.Name)!.Better != Better.None);
                _summary.Text = L.F("hist.summary", better, worse, same) + (a.VidPid != b.VidPid || a.Device != b.Device ? "  " + L.T("hist.diffdevice") : "");
                _summary.ForeColor = better > worse ? UiKit.Good : worse > better ? UiKit.Bad : UiKit.Muted;
            }
        }
        _table.EndUpdate();
    }

    private void Report()
    {
        var sel = Selected().OrderBy(r => r.AtUtc).ToList();
        // One run: its numbers and stored findings. Two runs of one test: a comparison table, A = the earlier one.
        string? text = sel.Count == 1 ? MarkdownReport.FromHistory(sel[0])
            : sel.Count == 2 && sel[0].Test == sel[1].Test ? MarkdownReport.Compare(sel[0], sel[1]) : null;
        if (text == null) return;
        try { Clipboard.SetText(text); _status.Text = L.T("ui.report.copied"); } catch { }
    }

    private void DeleteSelected()
    {
        var sel = Selected();
        if (sel.Count == 0) return;
        if (MessageBox.Show(this, L.F("hist.delete.confirm", sel.Count), "InputProbe", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        foreach (var r in sel) S.History.Delete(r.Id);
        Reload();
    }

    private void ClearAll()
    {
        if (_all.Count == 0) return;
        if (MessageBox.Show(this, L.F("hist.clear.confirm", _all.Count), "InputProbe", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        S.History.Clear();
        Reload();
    }

    /// <summary>Adds a result someone saved with the Save button, to compare one's own runs with it.</summary>
    private void Import()
    {
        using var dlg = new OpenFileDialog { Filter = "InputProbe JSON (*.json)|*.json", Multiselect = true };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        int ok = 0;
        var errors = new List<string>();
        foreach (var file in dlg.FileNames)
        {
            try
            {
                if (new FileInfo(file).Length > ResultImporter.MaxBytes) throw new InvalidDataException(L.T("hist.import.big"));
                var (header, result) = ResultImporter.Read(File.ReadAllText(file));
                S.History.Add(header, result, imported: true);
                ok++;
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                errors.Add($"{Path.GetFileName(file)}: {ex.Message}");
            }
        }
        if (ok > 0) S.NotifyHistoryChanged();
        _status.Text = L.F("hist.import.done", ok) + (errors.Count > 0 ? "  " + string.Join("; ", errors) : "");
        _status.ForeColor = errors.Count > 0 ? UiKit.Warn : UiKit.Good;
    }

    private void OpenFolder()
    {
        Directory.CreateDirectory(S.History.Folder);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{S.History.Folder}\"") { UseShellExecute = true });
    }
}
