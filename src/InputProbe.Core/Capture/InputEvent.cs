namespace InputProbe.Core.Capture;

public enum InputKind : byte { Mouse = 0, Keyboard = 1, Hid = 2 }

/// <summary>
/// One Raw Input report, stamped with the host's high-resolution clock (<see cref="System.Diagnostics.Stopwatch"/>)
/// at the moment the capture thread received it.
/// </summary>
/// <remarks>
/// <see cref="Batched"/> is true when the timestamp is not the report's own arrival: the report was drained from
/// Windows' raw input queue (GetRawInputBuffer) during a wake-up of the capture thread for another message, it
/// followed an earlier report of the same device in that wake-up, or it was not the first HID report of a
/// packet. Its timestamp is then the time of the wake-up, so the interval before it says nothing about the
/// device and the analysis leaves it out.
/// </remarks>
public struct InputEvent
{
    public long Ticks;
    public IntPtr Device;
    public InputKind Kind;
    public bool Batched;
    public bool Absolute;

    // Mouse
    public int Dx;
    public int Dy;
    public ushort ButtonFlags;
    public short WheelDelta;

    // Keyboard
    public ushort VKey;
    public ushort MakeCode;
    public ushort KeyFlags;

    // HID
    public int HidReportSize;
    /// <summary>Reports in the Raw Input packet this one came from (RAWHID.dwCount).</summary>
    public int HidReportCount;
    /// <summary>Position of this report in its packet, 0 for the first. Each report of a packet is its own event.</summary>
    public int HidReportIndex;
    /// <summary>The bytes of this HID report (game controllers only), for decoding sticks and buttons.</summary>
    public byte[]? HidData;

    public readonly bool IsKeyUp => (KeyFlags & 1) != 0;
    public readonly bool HasMotion => Dx != 0 || Dy != 0;
}

public static class RawMouseButtons
{
    public const ushort LeftDown = 0x0001, LeftUp = 0x0002;
    public const ushort RightDown = 0x0004, RightUp = 0x0008;
    public const ushort MiddleDown = 0x0010, MiddleUp = 0x0020;
    public const ushort X1Down = 0x0040, X1Up = 0x0080;
    public const ushort X2Down = 0x0100, X2Up = 0x0200;
    public const ushort Wheel = 0x0400, HWheel = 0x0800;

    /// <summary>Button index 0..4 (left, right, middle, back, forward) and whether it went down.</summary>
    public static IEnumerable<(int Button, bool Down)> Transitions(ushort flags)
    {
        for (int b = 0; b < 5; b++)
        {
            if ((flags & (1 << (2 * b))) != 0) yield return (b, true);
            if ((flags & (1 << (2 * b + 1))) != 0) yield return (b, false);
        }
    }
}
