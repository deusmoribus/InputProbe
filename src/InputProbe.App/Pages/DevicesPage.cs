using System.Diagnostics;
using System.Runtime.InteropServices;
using InputProbe.App.Ui;
using InputProbe.Core.Capture;
using InputProbe.Core.Localization;
using InputProbe.Core.SystemInfo;

namespace InputProbe.App.Pages;

/// <summary>All Raw Input devices with their live report rate, and a line about the system.</summary>
public sealed class DevicesPage : PageBase
{
    private readonly ListView _table = UiKit.Table(("dv.col.type", 110), ("dv.col.name", 360), ("dv.col.ids", 90), ("dv.col.conn", 110), ("dv.col.rate", 110));
    private readonly Button _refresh;
    private readonly Label _system = UiKit.Wrap();
    private readonly HelpPanel _hint = new("help.devices.sum", "help.devices.body");
    private readonly Label _promise = UiKit.Wrap("", UiKit.Bold, UiKit.Good);
    private readonly Label _usbTitle = UiKit.Text("", UiKit.Bold);
    private readonly Label _usbPaths = UiKit.Wrap();
    private readonly TreeView _usbTree = new() { Dock = DockStyle.Top, Height = 300, Font = UiKit.Base, ShowLines = true, BorderStyle = BorderStyle.FixedSingle };
    private long _lastUpdate;

    public DevicesPage(AppServices s) : base(s)
    {
        _refresh = UiKit.Button("", (_, _) => S.RefreshDevices());
        _table.Dock = DockStyle.Top;
        _table.Height = 320;
        _table.ShowItemToolTips = true;

        Controls.Add(_usbTree);
        Controls.Add(UiKit.Row(_usbPaths));
        Controls.Add(UiKit.Row(_usbTitle));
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
        _usbTitle.Text = L.T("usb.title");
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
        FillUsb();
    }

    private void FillUsb()
    {
        List<UsbNode> roots;
        List<UsbPath> paths;
        try { roots = UsbTree.Build(S.Devices, out paths); }
        catch { roots = new(); paths = new(); }

        _usbTree.BeginUpdate();
        _usbTree.Nodes.Clear();
        foreach (var r in roots) _usbTree.Nodes.Add(ToTree(r));
        _usbTree.ExpandAll();
        _usbTree.EndUpdate();

        var lines = paths
            .GroupBy(p => p.Device.Name + p.Controller)
            .Select(g => g.First())
            .Select(p => p.ExternalHubs == 0 ? L.F("usb.path.direct", p.Device.Name, p.Controller) : L.F("usb.path.hubs", p.Device.Name, p.Controller, p.ExternalHubs));
        _usbPaths.Text = paths.Count == 0 ? L.T("usb.none") : string.Join(Environment.NewLine, lines);
    }

    private static TreeNode ToTree(UsbNode n)
    {
        string kind = n.Kind switch
        {
            UsbNodeKind.HostController => "🖧 ", UsbNodeKind.RootHub => "◆ ", UsbNodeKind.Hub => "⑂ ", _ => "",
        };
        var t = new TreeNode(kind + n.Name) { ToolTipText = n.InstanceId };
        foreach (var d in n.InputDevices) t.Nodes.Add(new TreeNode($"→ {L.T("dv.type." + d.Kind)}: {d.Display}"));
        foreach (var c in n.Children) t.Nodes.Add(ToTree(c));
        return t;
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
