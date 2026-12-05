using InputProbe.Core.Analysis;
using InputProbe.Core.Localization;

namespace InputProbe.App.Ui;

public static class UiKit
{
    public static readonly Font Base = new("Segoe UI", 9.75f);
    public static readonly Font Bold = new("Segoe UI Semibold", 10f);
    public static readonly Font Big = new("Segoe UI Semibold", 20f);
    public static readonly Font Medium = new("Segoe UI", 11f);

    // Colours follow the current theme (see Theme).
    public static Color Good => Theme.P.Good;
    public static Color Warn => Theme.P.Warn;
    public static Color Bad => Theme.P.Bad;
    public static Color Muted => Theme.P.Muted;
    public static Color Accent => Theme.P.Accent;
    public static Color TextColor => Theme.P.Text;

    public static Color For(NoteLevel level) => level switch
    {
        NoteLevel.Good => Good,
        NoteLevel.Warning => Warn,
        NoteLevel.Problem => Bad,
        _ => Muted,
    };

    public static Color ForScore(double score) => score >= 8.5 ? Good : score >= 6 ? Warn : Bad;

    public static Label Text(string text = "", Font? font = null, Color? color = null) => new()
    {
        Text = text, AutoSize = true, Font = font ?? Base, ForeColor = color ?? TextColor,
        Margin = new Padding(3, 6, 3, 3), UseMnemonic = false,
    };

    /// <summary>A label that wraps to the width of its parent.</summary>
    public static Label Wrap(string text = "", Font? font = null, Color? color = null)
    {
        var l = new Label { Text = text, AutoSize = true, UseMnemonic = false, Font = font ?? Base, ForeColor = color ?? Muted, Margin = new Padding(3, 4, 3, 6), MaximumSize = new Size(900, 0) };
        return l;
    }

    public static Button Button(string text, EventHandler click)
    {
        var b = new Button { Text = text, AutoSize = true, UseMnemonic = false, Font = Base, Padding = new Padding(8, 2, 8, 2), Margin = new Padding(3, 2, 3, 2), UseVisualStyleBackColor = true };
        b.Click += click;
        return b;
    }

    public static ComboBox Combo(int width = 180)
    {
        return new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width, Font = Base, Margin = new Padding(3, 3, 10, 3) };
    }

    public static FlowLayoutPanel Row(params Control[] controls)
    {
        var p = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Dock = DockStyle.Top, Padding = new Padding(0, 2, 0, 2) };
        p.Controls.AddRange(controls);
        return p;
    }

    public static ListView Table(params (string Key, int Width)[] columns)
    {
        var lv = new ListView { View = View.Details, FullRowSelect = true, GridLines = true, Font = Base, HeaderStyle = ColumnHeaderStyle.Nonclickable };
        foreach (var (key, w) in columns) lv.Columns.Add(new ColumnHeader { Tag = key, Width = w });
        // Headers are painted here so they follow the theme; rows keep the default drawing.
        lv.OwnerDraw = true;
        lv.DrawItem += (_, e) => e.DrawDefault = true;
        lv.DrawSubItem += (_, e) => e.DrawDefault = true;
        lv.DrawColumnHeader += (_, e) =>
        {
            using var back = new SolidBrush(Theme.P.Surface);
            e.Graphics.FillRectangle(back, e.Bounds);
            using var line = new Pen(Theme.P.Border);
            e.Graphics.DrawLine(line, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom);
            e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            var r = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, e.Bounds.Width - 6, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header?.Text ?? "", Bold, r, Theme.P.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };
        return lv;
    }

    public static void Localize(ListView lv)
    {
        foreach (ColumnHeader c in lv.Columns) if (c.Tag is string key) c.Text = L.T(key);
    }

    public static string N(double v, string fmt = "0.0") => double.IsNaN(v) ? "—" : v.ToString(fmt, L.Culture);

    /// <summary>Saves text files next to each other via a save dialog. Returns the main path or null.</summary>
    public static string? SaveDialog(IWin32Window owner, string baseName, string json, string? csv = null)
    {
        using var dlg = new SaveFileDialog
        {
            FileName = $"InputProbe_{baseName}_{DateTime.Now:yyyyMMdd_HHmmss}.json",
            Filter = "JSON (*.json)|*.json",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(owner) != DialogResult.OK) return null;
        File.WriteAllText(dlg.FileName, json);
        if (csv != null) File.WriteAllText(Path.ChangeExtension(dlg.FileName, ".csv"), csv);
        return dlg.FileName;
    }
}

/// <summary>Read-only list of findings, coloured by level.</summary>
public sealed class NotesView : RichTextBox
{
    public NotesView()
    {
        ReadOnly = true;
        BorderStyle = BorderStyle.None;
        BackColor = Theme.P.Back;
        Font = UiKit.Base;
        ScrollBars = RichTextBoxScrollBars.Vertical;
        DetectUrls = false;
        TabStop = false;
    }

    public void Show(IEnumerable<Note> notes, string? statusLine = null, NoteLevel statusLevel = NoteLevel.Warning)
    {
        Clear();
        if (!string.IsNullOrEmpty(statusLine)) Append("■ " + statusLine, UiKit.For(statusLevel), bold: true);
        foreach (var n in notes)
        {
            string bullet = n.Level switch { NoteLevel.Good => "✓ ", NoteLevel.Problem => "✗ ", NoteLevel.Warning => "! ", _ => "· " };
            Append(bullet + L.Format(n), UiKit.For(n.Level));
        }
        SelectionStart = 0;
        ScrollToCaret();
    }

    public void ShowText(string text, Color? color = null)
    {
        Clear();
        Append(text, color ?? UiKit.Muted);
    }

    private void Append(string text, Color color, bool bold = false)
    {
        SelectionStart = TextLength;
        SelectionLength = 0;
        SelectionColor = color;
        SelectionFont = bold ? UiKit.Bold : UiKit.Base;
        AppendText(text + Environment.NewLine);
    }
}
