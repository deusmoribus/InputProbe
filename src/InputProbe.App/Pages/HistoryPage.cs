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
    private readonly Button _compare, _report, _delete, _clear, _folder;
    private readonly HelpPanel _help = new("help.history.sum", "help.history.body");
    private readonly Label _status = UiKit.Text("", UiKit.Medium);
    private readonly ListView _runs = UiKit.Table(("hist.col.when", 140), ("hist.col.test", 150), ("hist.col.device", 300), ("hist.col.result", 260));
    private readonly Label _summary = UiKit.Text("", UiKit.Bold);
    private readonly ListView _table = UiKit.Table(("hist.col.metric", 190), ("hist.col.a", 130), ("hist.col.b", 130), ("hist.col.delta", 110), ("hist.col.verdict", 110));
    private List<RunRecord> _all = new();

    public HistoryPage(AppServices s) : base(s)
    {
        _compare = UiKit.Button("", (_, _) => ShowSelection());
        _report = UiKit.Button("", (_, _) => Report());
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

        Controls.Add(_table);
        Controls.Add(UiKit.Row(_summary));
        Controls.Add(_runs);
        Controls.Add(UiKit.Row(_status));
        Controls.Add(_help);
        Controls.Add(UiKit.Row(_enabled, _compare, _report, _delete, _clear, _folder));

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
                string.IsNullOrEmpty(r.VidPid) ? r.Device : $"{r.Device} [{r.VidPid}]", Headline(r),
            }) { Tag = r };
            _runs.Items.Add(item);
        }
        _runs.EndUpdate();
        UpdateStatus();
        ShowSelection();
    }

    private void UpdateStatus()
    {
        _status.Text = !AppServices.HistoryEnabled ? L.T("hist.off") : _all.Count == 0 ? L.T("hist.empty") : L.T("hist.pick");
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
        _report.Enabled = sel.Count == 1;
        _delete.Enabled = sel.Count > 0;
        _clear.Enabled = _all.Count > 0;
        _table.BeginUpdate();
        _table.Items.Clear();
        _summary.Text = "";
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
        var sel = Selected();
        if (sel.Count != 1) return;
        var r = sel[0];
        // Rebuild a short report from the stored numbers; findings are not stored, so only the table is included.
        var h = new ExportHeader("InputProbe", r.Version, r.Test, r.AtUtc, r.Device, r.VidPid, r.Connection, Environment.OSVersion.VersionString);
        var lines = new List<string>
        {
            $"### InputProbe {r.Version} — {MarkdownReport.TestName(r.Test)}", "",
            $"- **Device:** {(string.IsNullOrEmpty(r.Device) ? "—" : r.Device)}{(string.IsNullOrEmpty(r.VidPid) ? "" : $" ({r.VidPid})")}", "",
            "| Metric | Value |", "|---|---|",
        };
        lines.AddRange(r.Metrics.Where(m => !double.IsNaN(m.Value)).Select(m => $"| {m.Name} | {m.Value.ToString(m.Format, CultureInfo.InvariantCulture)}{(m.Unit.Length > 0 && !m.Unit.StartsWith('/') ? " " : "")}{m.Unit} |"));
        lines.Add("");
        lines.Add("<sub>Measured with [InputProbe](https://github.com/deusmoribus/InputProbe) — host-side timing, not click-to-screen latency.</sub>");
        try { Clipboard.SetText(string.Join(Environment.NewLine, lines)); _status.Text = L.T("ui.report.copied"); } catch { }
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

    private void OpenFolder()
    {
        Directory.CreateDirectory(S.History.Folder);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{S.History.Folder}\"") { UseShellExecute = true });
    }
}
