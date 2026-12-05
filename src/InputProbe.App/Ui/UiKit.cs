using InputProbe.Core.Analysis;
using InputProbe.Core.Localization;

namespace InputProbe.App.Ui;

public static class UiKit
{
    public static readonly Font Base = new("Segoe UI", 9.75f);
    public static readonly Font Bold = new("Segoe UI Semibold", 10f);
    public static readonly Font Big = new("Segoe UI Semibold", 20f);
    public static readonly Font Medium = new("Segoe UI", 11f);

    public static readonly Color Good = Color.FromArgb(22, 128, 61);
    public static readonly Color Warn = Color.FromArgb(180, 100, 0);
    public static readonly Color Bad = Color.FromArgb(200, 30, 30);
    public static readonly Color Muted = Color.FromArgb(90, 96, 110);
    public static readonly Color Accent = Color.FromArgb(37, 99, 235);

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
        Text = text, AutoSize = true, Font = font ?? Base, ForeColor = color ?? SystemColors.ControlText,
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
        BackColor = SystemColors.Window;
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
