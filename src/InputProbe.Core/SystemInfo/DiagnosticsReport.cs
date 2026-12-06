using System.Text;
using InputProbe.Core.Analysis;
using InputProbe.Core.Localization;

namespace InputProbe.Core.SystemInfo;

/// <summary>
/// The System page as Markdown, for a forum post or a bug report: the Windows checks and, for each input device, its
/// USB host controller and the number of hubs in between. Names only — no device paths, instance IDs or serials.
/// </summary>
public static class DiagnosticsReport
{
    public static string Build(IReadOnlyList<Check> checks, IReadOnlyList<UsbPath> paths, string os, string version)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"### InputProbe {version} — System");
        sb.AppendLine();
        sb.AppendLine($"- **Windows:** {os.Replace("Microsoft Windows NT ", "")}");
        sb.AppendLine();
        if (checks.Count > 0)
        {
            sb.AppendLine("| Check | Value | |");
            sb.AppendLine("|---|---|---|");
            foreach (var c in checks)
            {
                string mark = c.Level switch { NoteLevel.Good => "✅", NoteLevel.Warning => "⚠️", NoteLevel.Problem => "❌", _ => "ℹ️" };
                sb.AppendLine($"| {Cell(L.T($"sys.{c.Id}.name"))} | {Cell(c.Shared ?? c.Value)} | {mark} |");
            }
            sb.AppendLine();
        }
        var usb = paths.Where(p => !string.IsNullOrEmpty(p.Controller)).ToList();
        if (usb.Count > 0)
        {
            sb.AppendLine("| Input device | Kind | USB controller | External hubs |");
            sb.AppendLine("|---|---|---|---|");
            // One row per physical device: a receiver or keyboard exposes several interfaces (mouse, keyboard, …).
            foreach (var g in usb.GroupBy(p => (p.Device.Name, p.Device.VidPid, p.Controller, p.ExternalHubs))
                                 .OrderBy(g => g.Min(p => KindOrder(p.Device))).ThenBy(g => g.Key.Name))
            {
                string device = g.Key.Name + (string.IsNullOrEmpty(g.Key.VidPid) ? "" : $" ({g.Key.VidPid})");
                string kinds = string.Join(", ", g.OrderBy(p => KindOrder(p.Device)).Select(p => KindName(p.Device)).Distinct());
                sb.AppendLine($"| {Cell(device)} | {kinds} | {Cell(g.Key.Controller)} | {g.Key.ExternalHubs} |");
            }
            sb.AppendLine();
        }
        sb.AppendLine("<sub>From [InputProbe](https://github.com/deusmoribus/InputProbe) — read-only, nothing was changed.</sub>");
        return sb.ToString();
    }

    private static string KindName(Capture.DeviceInfo d) => d.IsGameController ? "Controller" : d.Kind switch
    {
        Capture.InputKind.Mouse => "Mouse", Capture.InputKind.Keyboard => "Keyboard", _ => "HID",
    };

    private static int KindOrder(Capture.DeviceInfo d) => d.IsGameController ? 2 : (int)d.Kind switch { 0 => 0, 1 => 1, _ => 3 };

    private static string Cell(string s) => s.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
}
