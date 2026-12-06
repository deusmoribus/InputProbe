using InputProbe.App.Ui;
using InputProbe.Core.Analysis;
using InputProbe.Core.Localization;
using InputProbe.Core.SystemInfo;

namespace InputProbe.App.Pages;

/// <summary>Windows settings that matter for input, read-only, each with what it does and where to change it.</summary>
public sealed class SystemPage : PageBase
{
    private readonly Button _refresh, _copy;
    private readonly HelpPanel _help = new("help.system.sum", "help.system.body");
    private readonly Label _note = UiKit.Wrap("", UiKit.Bold, null);
    private readonly RichTextBox _list = new()
    {
        ReadOnly = true, BorderStyle = BorderStyle.None, Dock = DockStyle.Top, Height = 560, Font = UiKit.Base,
        ScrollBars = RichTextBoxScrollBars.None, DetectUrls = false, TabStop = false,
    };
    private List<Check> _checks = new();
    private int _lastWidth;

    public SystemPage(AppServices s) : base(s)
    {
        _refresh = UiKit.Button("", (_, _) => Run());
        _copy = UiKit.Button("", (_, _) => CopyDiagnostics());
        _list.SizeChanged += (_, e) => { if (_list.Width != _lastWidth) { _lastWidth = _list.Width; Render(); } }; // re-wrap on resize
        Stack(
            Card(UiKit.Row(_refresh, _copy), _help),
            Card(UiKit.Row(_note), _list));
        ApplyLanguage();
    }

    public override string TitleKey => "tab.system";

    public override void OnShown() => Run();

    public override void ApplyLanguage()
    {
        _refresh.Text = L.T("sys.refresh");
        _copy.Text = L.T("sys.copy");
        _note.Text = L.T("sys.note");
        _note.ForeColor = UiKit.Good;
        _help.ApplyLanguage();
        Render();
    }

    /// <summary>The checks and the USB path of every input device as Markdown, for a forum post or a bug report.</summary>
    private void CopyDiagnostics()
    {
        if (_checks.Count == 0) _checks = SystemChecks.Run();
        List<UsbPath> paths;
        try { UsbTree.Build(S.Devices, out paths); } catch { paths = new(); }
        try
        {
            Clipboard.SetText(DiagnosticsReport.Build(_checks, paths, Environment.OSVersion.VersionString, AppServices.Version));
            _note.Text = L.T("sys.copied");
        }
        catch (Exception ex) { _note.Text = ex.Message; }
    }

    private void Run()
    {
        _checks = SystemChecks.Run();
        Render();
    }

    private void Render()
    {
        _list.BackColor = Theme.P.Back;
        _list.Clear();
        foreach (var c in _checks)
        {
            string mark = c.Level switch { NoteLevel.Good => "●", NoteLevel.Warning => "▲", NoteLevel.Problem => "✗", _ => "○" };
            Append($"{mark}  {L.T($"sys.{c.Id}.name")}:  ", UiKit.Bold, UiKit.TextColor);
            Append(c.Value + "\n", UiKit.Bold, UiKit.For(c.Level));
            Append(L.T($"sys.{c.Id}.what") + "\n", UiKit.Base, UiKit.TextColor, 18);
            Append(L.T("sys.how") + L.T($"sys.{c.Id}.how") + "\n\n", UiKit.Base, UiKit.Muted, 18);
        }
        _list.SelectionStart = 0;
        _list.ScrollToCaret();
        // Grow to the text: one scroll bar (the page's) instead of a list scrolling inside a scrolling page.
        int last = Math.Max(0, _list.TextLength - 1);
        _list.Height = _list.TextLength == 0 ? 40 : _list.GetPositionFromCharIndex(last).Y + _list.Font.Height * 2 + 10;
    }

    private void Append(string text, Font font, Color color, int indent = 0)
    {
        _list.SelectionStart = _list.TextLength;
        _list.SelectionLength = 0;
        _list.SelectionFont = font;
        _list.SelectionColor = color;
        _list.SelectionIndent = indent;
        _list.AppendText(text);
    }
}
