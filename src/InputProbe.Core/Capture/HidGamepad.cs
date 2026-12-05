using System.Buffers.Binary;
using InputProbe.Core.Native;

namespace InputProbe.Core.Capture;

/// <summary>One axis a HID controller declares: usage page, usage, logical range and bit size.</summary>
public readonly record struct HidAxis(ushort Page, ushort Usage, int LogicalMin, int LogicalMax, int BitSize);

/// <summary>Which declared axis feeds which stick or trigger.</summary>
public sealed record HidAxisMap(HidAxis? LX, HidAxis? LY, HidAxis? RX, HidAxis? RY, HidAxis? LT, HidAxis? RT, bool SharedTriggers)
{
    public const ushort X = 0x30, Y = 0x31, Z = 0x32, Rx = 0x33, Ry = 0x34, Rz = 0x35;
    public const ushort Accelerator = 0xC4, Brake = 0xC5;

    public bool HasSticks => LX != null && LY != null;

    /// <summary>
    /// Picks a mapping from the declared axes, best effort:
    /// left stick = X/Y; right stick = Z/Rz when Rz exists (DualSense, DualShock 4, most generic pads), else Rx/Ry
    /// (Xbox over HID). Triggers = Rx/Ry when the right stick is Z/Rz (DualSense), Accelerator/Brake when declared,
    /// or Z as one shared axis (Xbox over HID: both triggers on one axis).
    /// </summary>
    public static HidAxisMap Choose(IReadOnlyList<HidAxis> axes)
    {
        HidAxis? Get(ushort page, ushort usage) => axes.Where(a => a.Page == page && a.Usage == usage).Select(a => (HidAxis?)a).FirstOrDefault();
        var x = Get(1, X); var y = Get(1, Y); var z = Get(1, Z); var rx = Get(1, Rx); var ry = Get(1, Ry); var rz = Get(1, Rz);
        var acc = Get(2, Accelerator); var brake = Get(2, Brake);
        if (rz != null && z != null)
            return new HidAxisMap(x, y, z, rz, rx ?? brake, ry ?? acc, false);
        if (rx != null && ry != null)
            return z != null && acc == null && brake == null
                ? new HidAxisMap(x, y, rx, ry, z, z, true)
                : new HidAxisMap(x, y, rx, ry, brake, acc, false);
        return new HidAxisMap(x, y, null, null, brake, acc, false);
    }
}

/// <summary>
/// Decodes sticks, triggers and buttons of a HID game controller from its raw reports with Windows' own HID
/// parser (HidP_*), so pads without XInput (DualSense, Switch Pro in HID mode, generic pads) get stick tests too.
/// </summary>
public sealed unsafe class HidGamepadDecoder
{
    private readonly byte[] _preparsed;
    public HidAxisMap Map { get; }
    public IReadOnlyList<HidAxis> Axes { get; }

    private HidGamepadDecoder(byte[] preparsed, List<HidAxis> axes)
    {
        _preparsed = preparsed;
        Axes = axes;
        Map = HidAxisMap.Choose(axes);
    }

    /// <summary>Which axes feed what, e.g. "left X/Y, right Z/Rz, triggers Rx/Ry".</summary>
    public string Describe()
    {
        static string N(HidAxis? a) => a is not { } x ? "—" : x.Page == 2 ? (x.Usage == HidAxisMap.Accelerator ? "Accel" : x.Usage == HidAxisMap.Brake ? "Brake" : $"2:{x.Usage:X2}")
            : x.Usage switch { HidAxisMap.X => "X", HidAxisMap.Y => "Y", HidAxisMap.Z => "Z", HidAxisMap.Rx => "Rx", HidAxisMap.Ry => "Ry", HidAxisMap.Rz => "Rz", _ => $"{x.Usage:X2}" };
        string trig = Map.SharedTriggers ? $"{N(Map.LT)} (shared)" : $"{N(Map.LT)}/{N(Map.RT)}";
        return $"left {N(Map.LX)}/{N(Map.LY)}, right {N(Map.RX)}/{N(Map.RY)}, triggers {trig}";
    }

    public static HidGamepadDecoder? Create(IntPtr device)
    {
        try
        {
            uint size = 0;
            Win32.GetRawInputDeviceInfo(device, Win32.RIDI_PREPARSEDDATA, null, ref size);
            if (size == 0) return null;
            var pre = new byte[size];
            fixed (byte* p = pre)
            {
                if (Win32.GetRawInputDeviceInfo(device, Win32.RIDI_PREPARSEDDATA, p, ref size) == uint.MaxValue) return null;
                byte* caps = stackalloc byte[64];
                if (Win32.HidP_GetCaps(p, caps) != Win32.HIDP_STATUS_SUCCESS) return null;
                ushort count = BinaryPrimitives.ReadUInt16LittleEndian(new ReadOnlySpan<byte>(caps + 48, 2)); // NumberInputValueCaps
                if (count == 0) return null;
                var vc = new byte[count * 72];
                fixed (byte* v = vc)
                {
                    if (Win32.HidP_GetValueCaps(0, v, ref count, p) != Win32.HIDP_STATUS_SUCCESS) return null;
                }
                var axes = ParseValueCaps(vc, count);
                return axes.Count == 0 ? null : new HidGamepadDecoder(pre, axes);
            }
        }
        catch { return null; }
    }

    /// <summary>HIDP_VALUE_CAPS (72 bytes each) → axes. Ranges are expanded to single usages.</summary>
    public static List<HidAxis> ParseValueCaps(ReadOnlySpan<byte> caps, int count)
    {
        var list = new List<HidAxis>();
        for (int i = 0; i < count && (i + 1) * 72 <= caps.Length; i++)
        {
            var c = caps.Slice(i * 72, 72);
            ushort page = BinaryPrimitives.ReadUInt16LittleEndian(c);
            bool isRange = c[12] != 0;
            int bits = BinaryPrimitives.ReadUInt16LittleEndian(c.Slice(18));
            int min = BinaryPrimitives.ReadInt32LittleEndian(c.Slice(40));
            int max = BinaryPrimitives.ReadInt32LittleEndian(c.Slice(44));
            ushort u0 = BinaryPrimitives.ReadUInt16LittleEndian(c.Slice(56));
            ushort u1 = isRange ? BinaryPrimitives.ReadUInt16LittleEndian(c.Slice(58)) : u0;
            if (max <= min && bits > 0 && bits < 32) { min = 0; max = (1 << bits) - 1; } // undeclared range: use the bit size
            for (int u = u0; u <= u1 && u - u0 < 64; u++) list.Add(new HidAxis(page, (ushort)u, min, max, bits));
        }
        return list;
    }

    /// <summary>Normalizes a raw value to −1…+1 over the logical range (sign-extending signed fields).</summary>
    public static double Normalize(uint raw, HidAxis a)
    {
        long v = raw;
        if (a.LogicalMin < 0 && a.BitSize is > 0 and < 32 && (raw & (1u << (a.BitSize - 1))) != 0) v = raw - (1L << a.BitSize);
        double span = (double)a.LogicalMax - a.LogicalMin;
        if (span <= 0) return 0;
        return Math.Clamp((v - a.LogicalMin) / span * 2 - 1, -1, 1);
    }

    private static double? Read(byte* pre, byte* rep, uint len, HidAxis? a)
    {
        if (a is not { } ax) return null;
        return Win32.HidP_GetUsageValue(0, ax.Page, 0, ax.Usage, out uint raw, pre, rep, len) == Win32.HIDP_STATUS_SUCCESS
            ? Normalize(raw, ax) : null;
    }

    public PadState? Decode(byte[] report)
    {
        if (!Map.HasSticks) return null;
        fixed (byte* pre = _preparsed)
        fixed (byte* rep = report)
        {
            uint len = (uint)report.Length;
            short Stick(double? v, bool invert) => (short)Math.Clamp(Math.Round((v ?? 0) * (invert ? -32767 : 32767)), -32768, 32767);
            byte Trig(double? v) => (byte)Math.Clamp(Math.Round(((v ?? -1) + 1) / 2 * 255), 0, 255);

            var s = new PadState
            {
                LX = Stick(Read(pre, rep, len, Map.LX), false), LY = Stick(Read(pre, rep, len, Map.LY), true), // HID Y grows downwards; XInput upwards
                RX = Stick(Read(pre, rep, len, Map.RX), false), RY = Stick(Read(pre, rep, len, Map.RY), true),
            };
            if (Map.SharedTriggers)
            {
                double z = Read(pre, rep, len, Map.LT) ?? 0; // one axis: one trigger pulls it one way, the other the other way
                s.LeftTrigger = (byte)Math.Clamp(Math.Round(Math.Max(0, z) * 255), 0, 255);
                s.RightTrigger = (byte)Math.Clamp(Math.Round(Math.Max(0, -z) * 255), 0, 255);
            }
            else { s.LeftTrigger = Trig(Read(pre, rep, len, Map.LT)); s.RightTrigger = Trig(Read(pre, rep, len, Map.RT)); }

            ushort* usages = stackalloc ushort[32];
            uint n = 32;
            if (Win32.HidP_GetUsages(0, 9, 0, usages, ref n, pre, rep, (uint)report.Length) == Win32.HIDP_STATUS_SUCCESS)
                for (int i = 0; i < n; i++) if (usages[i] is >= 1 and <= 16) s.Buttons |= (ushort)(1 << (usages[i] - 1));
            return s;
        }
    }
}
