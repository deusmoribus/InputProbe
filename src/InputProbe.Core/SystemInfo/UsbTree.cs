using InputProbe.Core.Capture;
using InputProbe.Core.Native;

namespace InputProbe.Core.SystemInfo;

public enum UsbNodeKind { HostController, RootHub, Hub, Composite, Device, HidInterface, Other }

public sealed class UsbNode
{
    public string InstanceId { get; init; } = "";
    public string Name { get; set; } = "";
    public string Service { get; set; } = "";
    public UsbNodeKind Kind { get; set; }
    public List<UsbNode> Children { get; } = new();
    public List<DeviceInfo> InputDevices { get; } = new();
}

/// <summary>Where an input device hangs in the USB tree: its host controller and the hubs on the way.</summary>
public sealed record UsbPath(DeviceInfo Device, string Controller, int ExternalHubs, List<string> Chain);

/// <summary>
/// Read-only walk of the device tree (cfgmgr32) from each input device up to its USB host controller.
/// It shows what Windows knows; a socket on the case's front panel or in a monitor appears as a hub.
/// </summary>
public static unsafe class UsbTree
{
    private static Win32.DEVPROPKEY FriendlyName = new("a45c254e-df1c-4efd-8020-67d146a850e0", 14);
    private static Win32.DEVPROPKEY DeviceDesc = new("a45c254e-df1c-4efd-8020-67d146a850e0", 2);
    private static Win32.DEVPROPKEY Service = new("a45c254e-df1c-4efd-8020-67d146a850e0", 6);
    private static Win32.DEVPROPKEY BusReportedDesc = new("540b947e-8b40-45bc-a8a2-6a0b894cbda2", 4);

    /// <summary>"\\?\HID#VID_046D&amp;PID_C547&amp;MI_01#8&amp;1d1e&amp;0&amp;0000#{guid}" → "HID\VID_046D&amp;PID_C547&amp;MI_01\8&amp;1d1e&amp;0&amp;0000".</summary>
    public static string InstanceIdFromPath(string path)
    {
        string p = path.StartsWith(@"\\?\") ? path[4..] : path;
        var parts = p.Split('#');
        if (parts.Length >= 4 && parts[^1].StartsWith("{")) parts = parts[..^1];
        return string.Join('\\', parts);
    }

    public static UsbNodeKind Classify(string instanceId, string service)
    {
        string id = instanceId.ToUpperInvariant(), s = service.ToUpperInvariant();
        if (id.StartsWith(@"USB\ROOT_HUB")) return UsbNodeKind.RootHub;
        if (s is "USBXHCI" or "USBEHCI" or "USBOHCI" or "USBUHCI" || (id.StartsWith(@"PCI\") && s.Contains("USB"))) return UsbNodeKind.HostController;
        if (s is "USBHUB3" or "USBHUB" or "USBHUB20") return UsbNodeKind.Hub;
        if (s == "USBCCGP") return UsbNodeKind.Composite;
        if (id.StartsWith(@"HID\") || s is "HIDUSB" or "MOUHID" or "KBDHID") return id.StartsWith(@"USB\") ? UsbNodeKind.Device : UsbNodeKind.HidInterface;
        if (id.StartsWith(@"USB\")) return UsbNodeKind.Device;
        return UsbNodeKind.Other;
    }

    /// <summary>Builds the tree of host controllers → hubs → devices for the given input devices.</summary>
    public static List<UsbNode> Build(IEnumerable<DeviceInfo> devices, out List<UsbPath> paths)
    {
        var nodes = new Dictionary<string, UsbNode>(StringComparer.OrdinalIgnoreCase);
        var roots = new List<UsbNode>();
        paths = new List<UsbPath>();

        foreach (var dev in devices)
        {
            if (string.IsNullOrEmpty(dev.Path)) continue;
            if (Win32.CM_Locate_DevNodeW(out uint inst, InstanceIdFromPath(dev.Path), 0) != Win32.CR_SUCCESS) continue;

            // Walk up to the host controller.
            var chain = new List<UsbNode>();
            for (int guard = 0; guard < 16; guard++)
            {
                string id = GetId(inst);
                if (!nodes.TryGetValue(id, out var node))
                {
                    string svc = GetString(inst, ref Service);
                    node = new UsbNode
                    {
                        InstanceId = id, Service = svc, Kind = Classify(id, svc),
                        Name = FirstNonEmpty(GetString(inst, ref FriendlyName), GetString(inst, ref BusReportedDesc), GetString(inst, ref DeviceDesc), id),
                    };
                    nodes[id] = node;
                }
                chain.Add(node);
                if (node.Kind == UsbNodeKind.HostController) break;
                if (Win32.CM_Get_Parent(out uint parent, inst, 0) != Win32.CR_SUCCESS) break;
                inst = parent;
            }
            if (!chain.Any(n => n.Kind == UsbNodeKind.HostController)) continue; // not USB (Bluetooth, virtual, PS/2)

            chain[0].InputDevices.Add(dev);
            for (int i = chain.Count - 1; i > 0; i--)
                if (!chain[i].Children.Contains(chain[i - 1])) chain[i].Children.Add(chain[i - 1]);
            var top = chain[^1];
            if (!roots.Contains(top)) roots.Add(top);

            int hubs = chain.Count(n => n.Kind == UsbNodeKind.Hub);
            paths.Add(new UsbPath(dev, top.Name, hubs, chain.AsEnumerable().Reverse().Select(n => n.Name).ToList()));
        }
        return roots;
    }

    private static string FirstNonEmpty(params string[] s) => s.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "";

    private static string GetId(uint inst)
    {
        char* buf = stackalloc char[512];
        return Win32.CM_Get_Device_IDW(inst, buf, 512, 0) == Win32.CR_SUCCESS ? new string(buf) : "";
    }

    private static string GetString(uint inst, ref Win32.DEVPROPKEY key)
    {
        uint size = 0;
        Win32.CM_Get_DevNode_PropertyW(inst, ref key, out _, null, ref size, 0);
        if (size == 0 || size > 4096) return "";
        byte* buf = stackalloc byte[(int)size + 2];
        if (Win32.CM_Get_DevNode_PropertyW(inst, ref key, out uint type, buf, ref size, 0) != Win32.CR_SUCCESS) return "";
        return type == 0x12 ? new string((char*)buf).TrimEnd('\0') : ""; // DEVPROP_TYPE_STRING
    }
}
