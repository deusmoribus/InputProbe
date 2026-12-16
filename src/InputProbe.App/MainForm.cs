using InputProbe.App.Pages;
using InputProbe.App.Ui;
using InputProbe.Core.Capture;
using InputProbe.Core.Localization;

namespace InputProbe.App;

/// <summary>Header (title, theme, language), left navigation and the selected page.</summary>
public sealed class MainForm : Form
{
    private readonly AppServices _s;
    private readonly NavRail _nav = new();
    private readonly Panel _content = new() { Dock = DockStyle.Fill, Padding = new Padding(0) };
    private readonly List<PageBase> _pages = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 16 };
    private readonly List<InputEvent> _buffer = new(32768);
    private readonly ComboBox _lang = UiKit.Combo(120);
    private readonly Label _langLabel = UiKit.Text();
    private readonly ComboBox _theme = UiKit.Combo(140);
    private readonly Label _themeLabel = UiKit.Text();
    private readonly Label _title = UiKit.Text("InputProbe", UiKit.Title);
    private readonly Label _subtitle = UiKit.Text("", UiKit.Small);
    private readonly Label _logo = new() { Text = "", AutoSize = false, Size = new Size(40, 40), TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe MDL2 Assets", 18f), Margin = new Padding(0, 6, 8, 0) };
    private PageBase? _active;

    private static readonly (string Glyph, int Page)[] Nav =
    {
        ("", 0), // Mouse Delivery — mouse
        ("", 1), // Mouse Sensor — diagnostic
        ("", 2), // Clicks — touch pointer
        ("", 3), // Keyboard
        ("", 4), // Controller — game
        ("", 5), // History
        ("", 6), // System
        ("", 7), // Devices
    };

    public MainForm()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = UiKit.Base;
        Size = new Size(1320, 900);
        MinimumSize = new Size(1000, 640);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.P.Surface;

        _s = new AppServices();
        _pages.AddRange(new PageBase[]
        {
            new DeliveryPage(_s), new SensorPage(_s), new ClicksPage(_s), new KeyboardPage(_s), new GamepadPage(_s),
            new HistoryPage(_s), new SystemPage(_s), new DevicesPage(_s),
        });
        foreach (var p in _pages) { p.Visible = false; _content.Controls.Add(p); }
        foreach (var (glyph, page) in Nav) _nav.Add(glyph, () => L.T(_pages[page].TitleKey));
        _nav.SelectedChanged += i => Activate(_pages[i]);

        _lang.Items.AddRange(new object[] { new Choice("Русский", Lang.Ru), new Choice("English", Lang.En), new Choice("中文", Lang.Zh) });
        _lang.SelectedIndex = (int)L.Current;
        _lang.SelectedIndexChanged += (_, _) =>
        {
            if (_lang.SelectedItem is Choice { Value: Lang l } && l != L.Current) { L.Set(l); AppServices.SaveSettings(); }
        };
        L.Changed += OnLanguageChanged;
        _theme.SelectedIndexChanged += (_, _) =>
        {
            if (_theme.SelectedItem is Choice { Value: ThemeMode m } && m != Theme.Mode) { Theme.Set(m); AppServices.SaveSettings(); }
        };
        Theme.Changed += ApplyTheme;

        // Header: logo, title and version on the left; theme and language on the right.
        var header = new TableLayoutPanel { Dock = DockStyle.Top, Height = 62, ColumnCount = 6, RowCount = 1, Padding = new Padding(16, 6, 16, 6) };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++) header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var titles = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        _title.Margin = new Padding(0, 4, 0, 0);
        _subtitle.Margin = new Padding(2, 0, 0, 0);
        titles.Controls.Add(_title);
        titles.Controls.Add(_subtitle);
        header.Controls.Add(_logo, 0, 0);
        header.Controls.Add(titles, 1, 0);
        foreach (var c in new Control[] { _themeLabel, _theme, _langLabel, _lang }) c.Anchor = AnchorStyles.Left;
        _themeLabel.Margin = _langLabel.Margin = new Padding(3, 3, 4, 3);
        header.Controls.Add(_themeLabel, 2, 0);
        header.Controls.Add(_theme, 3, 0);
        header.Controls.Add(_langLabel, 4, 0);
        header.Controls.Add(_lang, 5, 0);
        var headerLine = new Panel { Dock = DockStyle.Top, Height = 1, Tag = "line" };


        Controls.Add(_content);
        Controls.Add(_nav);
        Controls.Add(headerLine);
        Controls.Add(header);

        ApplyLanguage(pages: false); // each page already applied its texts when it was built
        Activate(_pages[0]);

        _timer.Tick += (_, _) => Pump();
        _timer.Start();

        // Pages are built with the current theme's colours; here only the window frame and native parts need it.
        HandleCreated += (_, _) => Theme.Apply(this);
        Shown += (_, _) =>
        {
            if (_s.Capture.StartupError != null && !SelfTesting)
                MessageBox.Show(this, L.F("app.capture.error", _s.Capture.StartupError), "InputProbe", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
    }

    /// <summary>Ctrl+1…Ctrl+8 open the pages in menu order, from anywhere in the window.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // Not on the Keyboard page: there Ctrl and digits are keys under test.
        if ((keyData & Keys.Modifiers) == Keys.Control && _active is not KeyboardPage)
        {
            int digit = (keyData & Keys.KeyCode) - Keys.D1;
            if (digit >= 0 && digit < _pages.Count) { _nav.Selected = digit; return true; }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>Set by --selftest: no message boxes, nothing that waits for a person.</summary>
    public static bool SelfTesting { get; set; }

    /// <summary>
    /// --selftest: every page in every language and theme, with the preview result, laid out and painted into a
    /// bitmap and ticked a few times. Changes language and theme in memory only and restores them; writes nothing.
    /// Throws on the first failure. Used by CI on the built and the published program.
    /// </summary>
    public string RunSelfTest()
    {
        var log = new System.Text.StringBuilder();
        var startLang = L.Current;
        var startTheme = Theme.Mode;
        using var bmp = new Bitmap(Math.Max(200, ClientSize.Width), Math.Max(200, ClientSize.Height));
        try
        {
            foreach (var theme in new[] { ThemeMode.Light, ThemeMode.Dark })
            {
                Theme.Set(theme);
                foreach (var lang in new[] { Lang.En, Lang.Ru, Lang.Zh })
                {
                    L.Set(lang);
                    ShowPreview();
                    foreach (var page in _pages)
                    {
                        Activate(page);
                        page.PerformLayout();
                        for (int i = 0; i < 3; i++) Pump();
                        DrawToBitmap(bmp, new Rectangle(Point.Empty, bmp.Size));
                        log.AppendLine($"ok  {theme,-5} {lang} {page.TitleKey}");
                    }
                }
            }
        }
        finally
        {
            Theme.Set(startTheme);
            L.Set(startLang);
            Activate(_pages[0]);
        }
        log.AppendLine($"InputProbe {AppServices.Version}: {_pages.Count} pages x 2 themes x 3 languages passed");
        return log.ToString();
    }

    /// <summary>Developer preview: synthetic results on the pages that support it (see DeliveryPage.ShowPreview).</summary>
    public void ShowPreview()
    {
        foreach (var p in _pages.OfType<DeliveryPage>()) p.ShowPreview();
    }

    private void Activate(PageBase page)
    {
        if (_active == page) return;
        _active?.OnHidden();
        if (_active != null) _active.Visible = false;
        _active = page;
        page.Visible = true;
        page.BringToFront();
        page.AutoScrollPosition = new Point(0, 0);
        page.OnShown();
    }

    private void Pump()
    {
        _buffer.Clear();
        _s.Capture.Drain(_buffer);
        if (_buffer.Count > 0)
        {
            _s.Observe(_buffer);
            _active?.OnEvents(_buffer);
        }
        _active?.OnTick();
    }

    private void OnLanguageChanged()
    {
        SuspendLayout();
        UiKit.RemapFonts(this); // Chinese uses Microsoft YaHei UI
        ApplyLanguage();
        ResumeLayout(true);
        Invalidate(true);
    }

    private void ApplyLanguage() => ApplyLanguage(pages: true);

    private void ApplyLanguage(bool pages)
    {
        Text = L.T("app.title") + "  " + AppServices.Version;
        _title.Text = "InputProbe";
        _subtitle.Text = L.T("app.title").Replace("InputProbe — ", "") + " · v" + AppServices.Version;
        _langLabel.Text = L.T("app.lang");
        _themeLabel.Text = L.T("app.theme");
        var keep = Theme.Mode;
        _theme.Items.Clear();
        _theme.Items.Add(new Choice(L.T("theme.system"), ThemeMode.System));
        _theme.Items.Add(new Choice(L.T("theme.light"), ThemeMode.Light));
        _theme.Items.Add(new Choice(L.T("theme.dark"), ThemeMode.Dark));
        _theme.SelectedIndex = (int)keep;
        if (pages) foreach (var p in _pages) p.ApplyLanguage();
        _nav.Invalidate();
    }

    /// <summary>Re-colours every control and re-renders texts and charts that were painted with the old colours.</summary>
    private void ApplyTheme()
    {
        SuspendLayout();
        BackColor = Theme.P.Surface;
        Theme.Apply(this);
        foreach (var p in _pages) p.ApplyLanguage();
        Theme.Apply(this);
        foreach (Control c in Controls) if (c.Tag as string == "line") c.BackColor = Theme.P.Border;
        _logo.ForeColor = Theme.P.Accent;
        _subtitle.ForeColor = Theme.P.Muted;
        ResumeLayout(true);
        Invalidate(true);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _active?.OnHidden();
        _s.Dispose();
        base.OnFormClosed(e);
    }
}
