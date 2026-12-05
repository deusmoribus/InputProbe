using System.Diagnostics;
using System.Runtime.InteropServices;
using InputProbe.App.Ui;
using InputProbe.Core.Capture;
using InputProbe.Core.Localization;

namespace InputProbe.App.Pages;

/// <summary>All Raw Input devices with their live report rate, and a line about the system.</summary>
public sealed class DevicesPage : PageBase
{
    private readonly ListView _table = UiKit.Table(("dv.col.type", 110), ("dv.col.name", 360), ("dv.col.ids", 90), ("dv.col.conn", 110), ("dv.col.rate", 110));
    private readonly Button _refresh;
    private readonly Label _system = UiKit.Wrap();
    private readonly HelpPanel _hint = new("help.devices.sum", "help.devices.body");
    private readonly Label _promise = UiKit.Wrap("", UiKit.Bold, UiKit.Good);
    private readonly ToolTip _tip = new();
    private long _lastUpdate;

    public DevicesPage(AppServices s) : base(s)
    {
        _refresh = UiKit.Button("", (_, _) => S.RefreshDevices());
        _table.Dock = DockStyle.Top;
        _table.Height = 320;
        _table.ShowItemToolTips = true;

        Controls.Add(_table);
        Controls.Add(_hint);
        Controls.Add(UiKit.Row(_refresh));
        Controls.Add(UiKit.Row(_system));
        Controls.Add(UiKit.Row(_promise));

        S.DevicesChanged += Fill;
        ApplyLanguage();
    }

    public override string TitleKey => "tab.devices";

    public override void ApplyLanguage()
    {
        _refresh.Text = L.T("ui.refresh");
        _hint.ApplyLanguage();
        _promise.Text = L.T("app.promise");
        _system.Text = L.F("dv.system", Environment.OSVersion.Version, Stopwatch.Frequency / 1e6, Environment.ProcessorCount, RuntimeInformation.FrameworkDescription.Replace(".NET ", ""));
        UiKit.Localize(_table);
        Fill();
    }

    private void Fill()
    {
        _table.BeginUpdate();
        _table.Items.Clear();
        foreach (var d in S.Devices.OrderBy(d => d.Kind).ThenBy(d => d.Name))
        {
            var item = new ListViewItem(new[] { L.T("dv.type." + d.Kind), d.Name, d.VidPid, L.T("dv.conn." + d.Connection), "0" })
            {
                Tag = d.Handle,
                ToolTipText = d.Path,
            };
            _table.Items.Add(item);
        }
        _table.EndUpdate();
    }

    public override void OnTick()
    {
        if (Now - _lastUpdate < S.Freq / 2) return;
        _lastUpdate = Now;
        foreach (ListViewItem item in _table.Items)
        {
            if (item.Tag is not IntPtr h) continue;
            string rate = S.LiveRate(h).ToString();
            if (item.SubItems[4].Text != rate) item.SubItems[4].Text = rate;
        }
    }
}
