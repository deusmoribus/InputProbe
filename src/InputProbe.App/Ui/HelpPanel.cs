using System.ComponentModel;
using InputProbe.Core.Localization;

namespace InputProbe.App.Ui;

/// <summary>
/// A one-line summary that is always visible, and an expandable guide below it: how to measure, and what each
/// number means. The guide text uses a tiny markup:
/// "## Heading", "1. step", "• Term — meaning", "! warning line", anything else is a plain paragraph.
/// </summary>
public sealed class HelpPanel : Panel
{
    private readonly Label _summary = UiKit.Wrap();
    private readonly LinkLabel _toggle = new() { AutoSize = true, UseMnemonic = false, Font = UiKit.Bold, LinkColor = UiKit.Accent, ActiveLinkColor = UiKit.Accent, Margin = new Padding(3, 2, 3, 4) };
    private readonly RichTextBox _body = new()
    {
        ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Theme.P.HelpBack, Font = UiKit.Base,
        ScrollBars = RichTextBoxScrollBars.Vertical, DetectUrls = false, TabStop = false, Dock = DockStyle.Top, Height = 300,
    };
    private readonly Panel _bodyBox = new() { Dock = DockStyle.Top, Padding = new Padding(10, 6, 10, 6), BackColor = Theme.P.HelpBack };
    private string _summaryKey = "", _bodyKey = "";
    /// <summary>Whether guides start expanded; remembered in the settings (the first start shows them).</summary>
    public static bool ExpandedDefault { get; set; } = true;
    private bool _expanded;

    public HelpPanel(string summaryKey, string bodyKey)
    {
        Dock = DockStyle.Top;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _bodyBox.Controls.Add(_body);
        _bodyBox.Height = 320;
        _toggle.LinkClicked += (_, _) => { Expanded = !Expanded; ExpandedDefault = Expanded; AppServices.SaveSettings(); };
        _body.ContentsResized += (_, e) => FitHeight(e.NewRectangle.Height);

        Controls.Add(_bodyBox);
        Controls.Add(UiKit.Row(_toggle));
        Controls.Add(UiKit.Row(_summary));
        SetKeys(summaryKey, bodyKey);
        Expanded = ExpandedDefault;
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Expanded
    {
        // Visible reads false until the window is shown, so the state is kept separately.
        get => _expanded;
        set
        {
            _expanded = value;
            _bodyBox.Visible = value;
            _toggle.Text = L.T(value ? "help.hide" : "help.show");
        }
    }

    public void SetKeys(string summaryKey, string bodyKey)
    {
        _summaryKey = summaryKey;
        _bodyKey = bodyKey;
        ApplyLanguage();
    }

    public void ApplyLanguage()
    {
        _summary.Text = L.T(_summaryKey);
        _toggle.Text = L.T(Expanded ? "help.hide" : "help.show");
        Render(L.T(_bodyKey));
    }

    private void FitHeight(int contentHeight)
    {
        int h = Math.Clamp(contentHeight + 8, 80, 460);
        _body.Height = h;
        _bodyBox.Height = h + _bodyBox.Padding.Vertical;
    }

    private void Render(string text)
    {
        _body.BackColor = _bodyBox.BackColor = Theme.P.HelpBack;
        _body.Clear();
        var heading = new Font("Segoe UI Semibold", 10.5f);
        var term = UiKit.Bold;
        foreach (var raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.StartsWith("## "))
            {
                Append((_body.TextLength > 0 ? "\n" : "") + line[3..] + "\n", heading, UiKit.Accent, 0);
            }
            else if (line.StartsWith("• "))
            {
                int dash = line.IndexOf(" — ", StringComparison.Ordinal);
                if (dash > 0)
                {
                    Append("•  " + line[2..dash], term, Theme.P.Text, 12);
                    Append(line[dash..] + "\n", UiKit.Base, Theme.P.Text, 12);
                }
                else Append("•  " + line[2..] + "\n", UiKit.Base, Theme.P.Text, 12);
            }
            else if (line.StartsWith("! "))
            {
                Append(line[2..] + "\n", UiKit.Bold, UiKit.Warn, 0);
            }
            else if (line.Length > 2 && char.IsDigit(line[0]) && (line[1] == '.' || (char.IsDigit(line[1]) && line[2] == '.')))
            {
                Append(line + "\n", UiKit.Base, Theme.P.Text, 12);
            }
            else Append(line + "\n", UiKit.Base, UiKit.Muted, 0);
        }
        _body.SelectionStart = 0;
        _body.ScrollToCaret();
    }

    private void Append(string text, Font font, Color color, int indent)
    {
        _body.SelectionStart = _body.TextLength;
        _body.SelectionLength = 0;
        _body.SelectionFont = font;
        _body.SelectionColor = color;
        _body.SelectionIndent = indent;
        _body.SelectionHangingIndent = indent > 0 ? 14 : 0;
        _body.AppendText(text);
    }
}
