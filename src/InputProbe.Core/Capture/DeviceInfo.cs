using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using InputProbe.Core.Native;

namespace InputProbe.Core.Capture;

public enum Connection { Unknown, Usb, Bluetooth, Virtual }

public sealed record DeviceInfo(
    IntPtr Handle,
    InputKind Kind,
    string Path,
    string Name,
    ushort VendorId,
    ushort ProductId,
    ushort UsagePage,
    ushort Usage,
    Connection Connection)
{
    public bool IsGameController => Kind == InputKind.Hid && UsagePage == 1 && (Usage == 4 || Usage == 5);
    public string VidPid => VendorId == 0 && ProductId == 0 ? "" : $"{VendorId:X4}:{ProductId:X4}";
    public string Display => string.IsNullOrWhiteSpace(VidPid) ? Name : $"{Name}  [{VidPid}]";
}

public static partial class DeviceEnumerator
{
    [GeneratedRegex(@"VID_([0-9A-F]{4}).*?PID_([0-9A-F]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex UsbIds();

    // Bluetooth HID: "VID&0002054c" = vendor-id source (4 hex) + vendor id (4 hex).
    [GeneratedRegex(@"VID&[0-9A-F]{4}([0-9A-F]{4})_PID&([0-9A-F]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex BtIds();

    public static unsafe IReadOnlyList<DeviceInfo> List()
    {
        uint count = 0;
        uint itemSize = (uint)Marshal.SizeOf<Win32.RAWINPUTDEVICELIST>();
        if (Win32.GetRawInputDeviceList(null, ref count, itemSize) != 0 || count == 0) return Array.Empty<DeviceInfo>();
        var list = new Win32.RAWINPUTDEVICELIST[count + 8];
        count = (uint)list.Length;
        uint got = Win32.GetRawInputDeviceList(list, ref count, itemSize);
        if (got == uint.MaxValue) return Array.Empty<DeviceInfo>();

        var result = new List<DeviceInfo>();
        for (int i = 0; i < got; i++)
        {
            var item = list[i];
            var kind = item.Type switch { Win32.RIM_TYPEMOUSE => InputKind.Mouse, Win32.RIM_TYPEKEYBOARD => InputKind.Keyboard, _ => InputKind.Hid };
            string path = GetName(item.Device);
            ushort page = 0, usage = 0;
            if (kind == InputKind.Hid) (page, usage) = GetHidUsage(item.Device);
            if (kind == InputKind.Hid && !(page == 1 && (usage == 4 || usage == 5))) continue; // only game controllers among HID

            var (vid, pid) = ParseIds(path);
            string name = ReadProductString(path) ?? FallbackName(kind, path);
            result.Add(new DeviceInfo(item.Device, kind, path, name, vid, pid, page, usage, GuessConnection(path)));
        }
        return result;
    }

    public static (ushort Vid, ushort Pid) ParseIds(string path)
    {
        var m = UsbIds().Match(path);
        if (!m.Success) m = BtIds().Match(path);
        if (!m.Success) return (0, 0);
        return (Convert.ToUInt16(m.Groups[1].Value, 16), Convert.ToUInt16(m.Groups[2].Value, 16));
    }

    public static Connection GuessConnection(string path)
    {
        string p = path.ToUpperInvariant();
        if (p.Contains("BTHENUM") || p.Contains("BTHLEDEVICE") || p.Contains("{00001124-0000-1000-8000-00805F9B34FB}")) return Connection.Bluetooth;
        if (p.Contains("VID_") || p.Contains("USB")) return Connection.Usb;
        if (p.Contains("ROOT\\") || p.Contains("#ROOT#") || p.Contains("RDP") || p.Contains("VIGEM") || p.Contains("VIRTUAL")) return Connection.Virtual;
        return Connection.Unknown;
    }

    private static string FallbackName(InputKind kind, string path) => kind switch
    {
        InputKind.Mouse => path.Contains("RDP", StringComparison.OrdinalIgnoreCase) ? "Remote desktop mouse" : "Mouse",
        InputKind.Keyboard => "Keyboard",
        _ => "Game controller",
    };

    private static unsafe string GetName(IntPtr device)
    {
        uint chars = 0;
        Win32.GetRawInputDeviceInfo(device, Win32.RIDI_DEVICENAME, null, ref chars);
        if (chars == 0 || chars > 4096) return ""; // device paths are a few hundred characters; never a huge stackalloc
        char* buf = stackalloc char[(int)chars + 1];
        if (Win32.GetRawInputDeviceInfo(device, Win32.RIDI_DEVICENAME, buf, ref chars) == uint.MaxValue) return "";
        return new string(buf).TrimEnd('\0');
    }

    private static unsafe (ushort Page, ushort Usage) GetHidUsage(IntPtr device)
    {
        byte* info = stackalloc byte[32];
        *(uint*)info = 32;
        uint size = 32;
        if (Win32.GetRawInputDeviceInfo(device, Win32.RIDI_DEVICEINFO, info, ref size) == uint.MaxValue) return (0, 0);
        return (*(ushort*)(info + 20), *(ushort*)(info + 22));
    }

    /// <summary>Opens the HID collection with no access rights (query only) and reads its product string.</summary>
    private static unsafe string? ReadProductString(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        IntPtr h = Win32.CreateFile(path, 0, Win32.FILE_SHARE_READ | Win32.FILE_SHARE_WRITE, IntPtr.Zero, Win32.OPEN_EXISTING, 0, IntPtr.Zero);
        if (h == IntPtr.Zero || h == new IntPtr(-1)) return null;
        try
        {
            char* buf = stackalloc char[128];
            string? product = Win32.HidD_GetProductString(h, buf, 256) ? new string(buf).Trim('\0', ' ') : null;
            string? maker = Win32.HidD_GetManufacturerString(h, buf, 256) ? new string(buf).Trim('\0', ' ') : null;
            if (string.IsNullOrWhiteSpace(product)) return null;
            if (!string.IsNullOrWhiteSpace(maker) && !product.StartsWith(maker, StringComparison.OrdinalIgnoreCase)) return maker + " " + product;
            return product;
        }
        finally { Win32.CloseHandle(h); }
    }
}
