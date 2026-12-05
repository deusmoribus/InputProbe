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
        _ => new(),
    };
}
