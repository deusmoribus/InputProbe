using System.Globalization;
using System.Text;
using InputProbe.Core.Analysis;
using InputProbe.Core.History;
using InputProbe.Core.Localization;

namespace InputProbe.Core.Export;

/// <summary>
/// A short Markdown report to paste into a forum or chat: device, test, headline numbers and findings.
/// Holds no user name, computer name, device path or serial — only what the header shows.
/// </summary>
public static class MarkdownReport
{
    public static string Build(ExportHeader h, object result)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        string device = string.IsNullOrWhiteSpace(h.Device) ? "—" : h.Device + (string.IsNullOrEmpty(h.VidPid) ? "" : $" ({h.VidPid})");
        sb.AppendLine($"### InputProbe {h.Version} — {TestName(h.Test)}");
        sb.AppendLine();
        sb.AppendLine($"- **Device:** {device}{(string.IsNullOrEmpty(h.Connection) ? "" : ", " + h.Connection)}");
        sb.AppendLine($"- **Windows:** {ShortOs(h.Os)}");
        sb.AppendLine();
        var metrics = Summary.For(result).Where(m => !double.IsNaN(m.Value)).ToList();
        if (metrics.Count > 0)
        {
            sb.AppendLine("| Metric | Value |");
            sb.AppendLine("|---|---|");
            foreach (var m in metrics)
                sb.AppendLine($"| {m.Name} | {m.Value.ToString(m.Format, inv)}{(m.Unit.Length > 0 && !m.Unit.StartsWith('/') ? " " : "")}{m.Unit} |");
            sb.AppendLine();
        }
        var notes = NotesOf(result);
        if (notes.Count > 0)
        {
            foreach (var n in notes)
            {
                string mark = n.Level switch { NoteLevel.Good => "✅", NoteLevel.Problem => "❌", NoteLevel.Warning => "⚠️", _ => "ℹ️" };
                sb.AppendLine($"- {mark} {L.Format(n)}");
            }
            sb.AppendLine();
        }
        sb.AppendLine("<sub>Measured with [InputProbe](https://github.com/deusmoribus/InputProbe) — host-side timing, not click-to-screen latency.</sub>");
        return sb.ToString();
    }

    /// <summary>A report of a saved run: its numbers and the findings stored with it. Time in UTC.</summary>
    public static string FromHistory(RunRecord r)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine($"### InputProbe {r.Version} — {TestName(r.Test)}");
        sb.AppendLine();
        sb.AppendLine($"- **Device:** {DeviceOf(r)}");
        sb.AppendLine($"- **Measured:** {r.AtUtc.UtcDateTime.ToString("yyyy-MM-dd HH:mm", inv)} UTC");
        sb.AppendLine();
        var metrics = r.Metrics.Where(m => !double.IsNaN(m.Value)).ToList();
        if (metrics.Count > 0)
        {
            sb.AppendLine("| Metric | Value |");
            sb.AppendLine("|---|---|");
            foreach (var m in metrics) sb.AppendLine($"| {m.Name} | {Value(m, m.Value)} |");
            sb.AppendLine();
        }
        var notes = StoredNotes(r);
        foreach (var n in notes) sb.AppendLine($"- {Mark(n.Level)} {L.Format(n)}");
        if (notes.Count > 0) sb.AppendLine();
        sb.AppendLine(Footer);
        return sb.ToString();
    }

    /// <summary>Two saved runs of the same test side by side: A (earlier), B (later), the change and the verdict.</summary>
    public static string Compare(RunRecord a, RunRecord b)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine($"### InputProbe — {TestName(a.Test)}: A vs B");
        sb.AppendLine();
        sb.AppendLine($"- **A:** {DeviceOf(a)}, {a.AtUtc.UtcDateTime.ToString("yyyy-MM-dd HH:mm", inv)} UTC, v{a.Version}");
        sb.AppendLine($"- **B:** {DeviceOf(b)}, {b.AtUtc.UtcDateTime.ToString("yyyy-MM-dd HH:mm", inv)} UTC, v{b.Version}");
        sb.AppendLine();
        sb.AppendLine("| Metric | A | B | Δ | |");
        sb.AppendLine("|---|---|---|---|---|");
        var rows = HistoryStore.Compare(a, b);
        foreach (var row in rows)
        {
            var m = a.Get(row.Name)!;
            string delta = double.IsNaN(row.Delta) ? "—" : (row.Delta > 0 ? "+" : "") + row.Delta.ToString(m.Format.Split(';')[0].TrimStart('+'), inv);
            string verdict = m.Better == Better.None ? "" : row.Verdict > 0 ? "✅ " + L.T("hist.better") : row.Verdict < 0 ? "❌ " + L.T("hist.worse") : L.T("hist.same");
            sb.AppendLine($"| {row.Name} | {Value(m, row.A)} | {Value(m, row.B)} | {delta} | {verdict} |");
        }
        sb.AppendLine();
        int better = rows.Count(r => r.Verdict > 0), worse = rows.Count(r => r.Verdict < 0);
        int same = rows.Count(r => r.Verdict == 0 && a.Get(r.Name)!.Better != Better.None);
        sb.AppendLine(L.F("hist.summary", better, worse, same));
        sb.AppendLine();
        sb.AppendLine(Footer);
        return sb.ToString();
    }

    private const string Footer = "<sub>Measured with [InputProbe](https://github.com/deusmoribus/InputProbe) — host-side timing, not click-to-screen latency.</sub>";

    private static string DeviceOf(RunRecord r) =>
        (string.IsNullOrEmpty(r.Device) ? "—" : r.Device) + (string.IsNullOrEmpty(r.VidPid) ? "" : $" ({r.VidPid})");

    private static string Value(Metric m, double v) =>
        double.IsNaN(v) ? "—" : v.ToString(m.Format, CultureInfo.InvariantCulture) + (m.Unit.Length > 0 && !m.Unit.StartsWith('/') ? " " : "") + m.Unit;

    private static string Mark(NoteLevel l) => l switch { NoteLevel.Good => "✅", NoteLevel.Problem => "❌", NoteLevel.Warning => "⚠️", _ => "ℹ️" };

    /// <summary>The findings saved with a run (its "Notes", and a Delivery run's status first). Arguments come back
    /// as numbers and strings so the texts format as they did when measured.</summary>
    public static List<Note> StoredNotes(RunRecord r)
    {
        var list = new List<Note>();
        if (r.Result is not { ValueKind: System.Text.Json.JsonValueKind.Object } res) return list;
        if (res.TryGetProperty("StatusKey", out var sk) && sk.ValueKind == System.Text.Json.JsonValueKind.String)
            list.Add(Note.Of(NoteLevel.Warning, sk.GetString()!));
        if (!res.TryGetProperty("Notes", out var notes) || notes.ValueKind != System.Text.Json.JsonValueKind.Array) return list;
        foreach (var n in notes.EnumerateArray())
        {
            if (n.ValueKind != System.Text.Json.JsonValueKind.Object || !n.TryGetProperty("Key", out var key) || key.ValueKind != System.Text.Json.JsonValueKind.String) continue;
            var level = NoteLevel.Info;
            if (n.TryGetProperty("Level", out var lv))
            {
                if (lv.ValueKind == System.Text.Json.JsonValueKind.String) Enum.TryParse(lv.GetString(), out level);
                else if (lv.ValueKind == System.Text.Json.JsonValueKind.Number) level = (NoteLevel)lv.GetInt32();
            }
            var args = new List<object>();
            if (n.TryGetProperty("Args", out var a) && a.ValueKind == System.Text.Json.JsonValueKind.Array)
                foreach (var x in a.EnumerateArray())
                    args.Add(x.ValueKind switch
                    {
                        System.Text.Json.JsonValueKind.Number => x.GetDouble(),
                        System.Text.Json.JsonValueKind.String => x.GetString() ?? "",
                        System.Text.Json.JsonValueKind.True => true,
                        System.Text.Json.JsonValueKind.False => false,
                        _ => x.ToString(),
                    });
            double points = n.TryGetProperty("Points", out var p) && p.ValueKind == System.Text.Json.JsonValueKind.Number ? p.GetDouble() : 0;
            list.Add(new Note(level, key.GetString()!, args.ToArray(), points));
        }
        return list;
    }

    public static string TestName(string test) => test switch
    {
        "mouse-delivery" => "Mouse Delivery",
        "sensor-dpi" => "True DPI",
        "sensor-acceleration" => "Acceleration",
        "sensor-tracking" => "Tracking & Speed",
        "mouse-clicks" => "Clicks",
        "keyboard" => "Keyboard",
        "controller-delivery" => "Controller Delivery",
        "controller-idle" => "Stick Drift",
        "controller-range" => "Range & Triggers",
        "controller-buttons" => "Controller Buttons",
        "mouse-wakeup" => "Wake-up",
        _ => test,
    };

    private static string ShortOs(string os) => os.Replace("Microsoft Windows NT ", "");

    private static List<Note> NotesOf(object r) => r switch
    {
        DeliveryResult d => (d.StatusKey != null ? new List<Note> { Note.Of(NoteLevel.Warning, d.StatusKey) } : new()).Concat(d.Notes).ToList(),
        DpiResult d => d.Notes,
        AccelResult a => a.Notes,
        TrackingResult t => t.Notes,
        KeyboardResult k => k.Notes,
        SwitchResult s => s.Notes,
        IdleResult i => i.Notes,
        RangeResult g => g.Notes,
        WakeResult w => w.Notes,
        _ => new(),
    };
}
