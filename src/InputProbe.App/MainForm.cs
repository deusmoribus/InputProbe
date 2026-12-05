using InputProbe.App.Pages;
using InputProbe.App.Ui;
using InputProbe.Core.Capture;
using InputProbe.Core.Localization;

namespace InputProbe.App;

public sealed class MainForm : Form
{
    private readonly AppServices _s;
    private readonly ThemedTabControl _tabs = new() { Dock = DockStyle.Fill, Font = UiKit.Bold, Padding = new Point(14, 5) };
    private readonly List<PageBase> _pages = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 16 };
    private readonly List<InputEvent> _buffer = new(32768);
    private readonly ComboBox _lang = UiKit.Combo(110);
    private readonly Label _langLabel = UiKit.Text();
    private readonly ComboBox _theme = UiKit.Combo(130);
    private readonly Label _themeLabel = UiKit.Text();
    private readonly Label _title = UiKit.Text("", new Font("Segoe UI Semibold", 13f));
    private readonly ToolStripStatusLabel _promise = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private PageBase? _active;

    public MainForm()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = UiKit.Base;
        Size = new Size(1180, 860);
        MinimumSize = new Size(900, 600);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = SystemColors.Window;

        _s = new AppServices();
        _pages.AddRange(new PageBase[]
        {
            new DeliveryPage(_s), new SensorPage(_s), new ClicksPage(_s), new KeyboardPage(_s), new GamepadPage(_s),
            new HistoryPage(_s), new SystemPage(_s), new DevicesPage(_s),
        });
        foreach (var p in _pages)
        {
            var tab = new TabPage { Padding = new Padding(0), BackColor = SystemColors.Window };
            tab.Controls.Add(p);
            _tabs.TabPages.Add(tab);
        }
        _tabs.SelectedIndexChanged += (_, _) => Activate(_pages[_tabs.SelectedIndex]);

        _lang.Items.AddRange(new object[] { new Choice("Русский", Lang.Ru), new Choice("English", Lang.En) });
        _lang.SelectedIndex = L.Current == Lang.Ru ? 0 : 1;
        _lang.SelectedIndexChanged += (_, _) =>
        {
            L.Set(_lang.SelectedIndex == 0 ? Lang.Ru : Lang.En);
            AppServices.SaveSettings();
        };
        L.Changed += ApplyLanguage;
        _theme.SelectedIndexChanged += (_, _) =>
        {
            if (_theme.SelectedItem is Choice { Value: ThemeMode m } && m != Theme.Mode) { Theme.Set(m); AppServices.SaveSettings(); }
        };
        Theme.Changed += ApplyTheme;

        var top = new TableLayoutPanel { Dock = DockStyle.Top, Height = 44, ColumnCount = 5, Padding = new Padding(8, 4, 8, 0) };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++) top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.Controls.Add(_title, 0, 0);
        top.Controls.Add(_themeLabel, 1, 0);
        top.Controls.Add(_theme, 2, 0);
        top.Controls.Add(_langLabel, 3, 0);
        top.Controls.Add(_lang, 4, 0);

        var status = new StatusStrip { SizingGrip = false };
        status.Items.Add(_promise);

        Controls.Add(_tabs);
        Controls.Add(top);
        Controls.Add(status);

        ApplyLanguage();
        Activate(_pages[0]);

        _timer.Tick += (_, _) => Pump();
        _timer.Start();

        HandleCreated += (_, _) => Theme.Apply(this);
        Shown += (_, _) =>
        {
            Theme.Apply(this);
            if (_s.Capture.StartupError != null)
                MessageBox.Show(this, L.F("app.capture.error", _s.Capture.StartupError), "InputProbe", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
    }

    private void Activate(PageBase page)
    {
        if (_active == page) return;
        _active?.OnHidden();
        _active = page;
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

    private void ApplyLanguage()
    {
        Text = L.T("app.title") + "  " + AppServices.Version;
        _title.Text = L.T("app.title");
        _langLabel.Text = L.T("app.lang");
        _themeLabel.Text = L.T("app.theme");
        var keep = Theme.Mode;
        _theme.Items.Clear();
        _theme.Items.Add(new Choice(L.T("theme.system"), ThemeMode.System));
        _theme.Items.Add(new Choice(L.T("theme.light"), ThemeMode.Light));
        _theme.Items.Add(new Choice(L.T("theme.dark"), ThemeMode.Dark));
        _theme.SelectedIndex = (int)keep;
        _promise.Text = L.T("app.promise");
        for (int i = 0; i < _pages.Count; i++)
        {
            _tabs.TabPages[i].Text = L.T(_pages[i].TitleKey);
            _pages[i].ApplyLanguage();
        }
    }

    /// <summary>Re-colours every control and re-renders texts and charts that were painted with the old colours.</summary>
    private void ApplyTheme()
    {
        SuspendLayout();
        Theme.Apply(this);
        foreach (var p in _pages) p.ApplyLanguage();
        Theme.Apply(this);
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
