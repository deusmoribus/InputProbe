using InputProbe.Core.Analysis;
using InputProbe.Core.Localization;

namespace InputProbe.App.Ui;

public static class UiKit
{
    // ---------- fonts: Segoe UI, or Microsoft YaHei UI for Chinese (Segoe UI would fall back to a Japanese font) ----------
    private static readonly Dictionary<(string, float, FontStyle), Font> FontCache = new();

    public static string Family => L.Current == Lang.Zh ? "Microsoft YaHei UI" : "Segoe UI";

    public static Font Make(float size, bool strong)
    {
        bool zh = L.Current == Lang.Zh;
        string family = strong && !zh ? "Segoe UI Semibold" : Family;
        var style = strong && zh ? FontStyle.Bold : FontStyle.Regular;
        var key = (family, size, style);
        if (!FontCache.TryGetValue(key, out var f)) FontCache[key] = f = new Font(family, size, style);
        return f;
    }

    public static Font Base => Make(9.75f, false);
    public static Font Small => Make(8.25f, false);
    public static Font Bold => Make(10f, true);
    public static Font Medium => Make(11f, false);
    public static Font Title => Make(15f, true);
    public static Font Big => Make(20f, true);
    public static Font Huge => Make(26f, true);

    /// <summary>The same size and weight in the current language's family. Icon fonts are left alone.</summary>
    public static Font Remap(Font f)
    {
        if (f.Name.Contains("MDL2") || f.Name.Contains("Icons")) return f;
        return Make(f.Size, f.Bold || f.Name.Contains("Semibold"));
    }

    public static void RemapFonts(Control c)
    {
        c.Font = Remap(c.Font);
        foreach (Control child in c.Controls) RemapFonts(child);
    }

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

    public static Button Button(string text, EventHandler click) => ButtonOf(ButtonKind.Secondary, text, click);

    /// <summary>The main action of a page (Start): filled with the accent colour.</summary>
    public static Button Primary(string text, EventHandler click) => ButtonOf(ButtonKind.Primary, text, click);

    private static Button ButtonOf(ButtonKind kind, string text, EventHandler click)
    {
        var b = new ModernButton { Kind = kind, Text = text, Font = kind == ButtonKind.Primary ? Bold : Base, Margin = new Padding(3, 2, 6, 2) };
        b.Click += click;
        return b;
    }

    public static ComboBox Combo(int width = 180)
    {
        return new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width, Font = Base, Margin = new Padding(3, 5, 12, 3) };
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
        // The last column fills the rest of the width, so no unpainted header area is left on the right.
        void Fill()
        {
            if (lv.Columns.Count == 0 || !lv.IsHandleCreated) return;
            int used = 0;
            for (int i = 0; i < lv.Columns.Count - 1; i++) used += lv.Columns[i].Width;
            int w = lv.ClientSize.Width - used;
            var last = lv.Columns[^1];
            int min = last.Tag is string ? 80 : 40;
            if (w > min && last.Width != w) last.Width = w;
        }
        lv.Resize += (_, _) => Fill();
        lv.HandleCreated += (_, _) => Fill();
        lv.ColumnWidthChanged += (_, e) => { if (e.ColumnIndex < lv.Columns.Count - 1) Fill(); };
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

    /// <summary>Empties the list and collapses it, so an empty result takes no space.</summary>
    public new void Clear()
    {
        base.Clear();
        Height = 0;
    }

    /// <summary>Grows to fit the text (up to a limit, then scrolls).</summary>
    private void FitToText()
    {
        int last = Math.Max(0, TextLength - 1);
        int h = TextLength == 0 ? 0 : GetPositionFromCharIndex(last).Y + Font.Height + 10;
        Height = Math.Clamp(h, 0, 240);
    }

    public void Show(IEnumerable<Note> notes, string? statusLine = null, NoteLevel statusLevel = NoteLevel.Warning)
    {
        base.Clear();
        Height = 240;
        if (!string.IsNullOrEmpty(statusLine)) Append("■ " + statusLine, UiKit.For(statusLevel), bold: true);
        foreach (var n in notes)
        {
            string bullet = n.Level switch { NoteLevel.Good => "✓ ", NoteLevel.Problem => "✗ ", NoteLevel.Warning => "! ", _ => "· " };
            Append(bullet + L.Format(n), UiKit.For(n.Level));
        }
        SelectionStart = 0;
        ScrollToCaret();
        FitToText();
    }

    public void ShowText(string text, Color? color = null)
    {
        base.Clear();
        Height = 240;
        Append(text, color ?? UiKit.Muted);
        FitToText();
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
