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
        // Tag "wrap": cards set the maximum width to their own width, so the text wraps at the card's edge.
        var l = new Label { Text = text, AutoSize = true, UseMnemonic = false, Font = font ?? Base, ForeColor = color ?? Muted, Margin = new Padding(3, 4, 3, 6), MaximumSize = new Size(900, 0), Tag = "wrap" };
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
        return new ThemedCombo { Width = width, Font = Base, Margin = new Padding(3, 5, 12, 3) };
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
            // Too narrow: take the space from the widest other column so nothing is cut off on the right.
            while (w < 70 && lv.Columns.Count > 1)
            {
                var widest = lv.Columns.Cast<ColumnHeader>().Take(lv.Columns.Count - 1).OrderByDescending(c => c.Width).First();
                int take = Math.Min(70 - w, widest.Width - 60);
                if (take <= 0) break;
                widest.Width -= take;
                used -= take;
                w += take;
            }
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
            FileName = $"InputProbe_{baseName}_{DateTime.UtcNow:yyyyMMdd_HHmmss}Z.json", // UTC: a shared file must not show the time zone
            Filter = "JSON (*.json)|*.json",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(owner) != DialogResult.OK) return null;
        File.WriteAllText(dlg.FileName, json);
        if (csv != null) File.WriteAllText(Path.ChangeExtension(dlg.FileName, ".csv"), csv);
        return dlg.FileName;
    }
}

/// <summary>Read-only list of findings, coloured by level. Its height follows its text, so it takes no space when empty.</summary>
public sealed class NotesView : RichTextBox
{
    private const int MaxHeight = 240;
    private int _fittedWidth = -1;

    public NotesView()
    {
        ReadOnly = true;
        BorderStyle = BorderStyle.None;
        BackColor = Theme.P.Back;
        Font = UiKit.Base;
        ScrollBars = RichTextBoxScrollBars.None;
        DetectUrls = false;
        TabStop = false;
        Height = 0;
    }

    /// <summary>Empties the list and collapses it.</summary>
    public new void Clear()
    {
        base.Clear();
        Height = 0;
    }

    public void Show(IEnumerable<Note> notes, string? statusLine = null, NoteLevel statusLevel = NoteLevel.Warning)
    {
        base.Clear();
        var lines = new List<(string Text, Color Color, bool Bold)>();
        if (!string.IsNullOrEmpty(statusLine)) lines.Add(("■ " + statusLine, UiKit.For(statusLevel), true));
        foreach (var n in notes)
        {
            string bullet = n.Level switch { NoteLevel.Good => "✓ ", NoteLevel.Problem => "✗ ", NoteLevel.Warning => "! ", _ => "· " };
            lines.Add((bullet + L.Format(n), UiKit.For(n.Level), false));
        }
        for (int i = 0; i < lines.Count; i++)
            Append(lines[i].Text + (i < lines.Count - 1 ? "\n" : ""), lines[i].Color, lines[i].Bold);
        Fit(force: true);
    }

    public void ShowText(string text, Color? color = null)
    {
        base.Clear();
        Append(text, color ?? UiKit.Muted);
        Fit(force: true);
    }

    /// <summary>Inserts text with an explicit font and colour (AppendText does not keep the formatting reliably).</summary>
    private void Append(string text, Color color, bool bold = false)
    {
        SelectionStart = TextLength;
        SelectionLength = 0;
        SelectionFont = bold ? UiKit.Bold : UiKit.Base;
        SelectionColor = color;
        SelectedText = text;
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width != _fittedWidth) Fit(force: false); // text re-wraps at the new width
    }

    /// <summary>Height of the text at the current width, measured line by line (independent of the control's state).</summary>
    private void Fit(bool force)
    {
        if (TextLength == 0) { Height = 0; return; }
        if (Width < 50) return; // measured again once laid out
        if (!force && Width == _fittedWidth) return;
        _fittedWidth = Width;
        int width = Width - 10;
        int h = 6;
        foreach (var line in Text.Split('\n'))
            h += TextRenderer.MeasureText(line.Length == 0 ? " " : line, UiKit.Bold, new Size(width, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl).Height + 2;
        ScrollBars = h > MaxHeight ? RichTextBoxScrollBars.Vertical : RichTextBoxScrollBars.None;
        Height = Math.Min(h, MaxHeight);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Fit(force: true);
    }
}
