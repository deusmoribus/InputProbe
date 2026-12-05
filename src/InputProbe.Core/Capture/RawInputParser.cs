using System.Buffers.Binary;

namespace InputProbe.Core.Capture;

/// <summary>
/// Decodes RAWINPUT blocks from a byte buffer, as returned by GetRawInputData (one block) or
/// GetRawInputBuffer (several blocks, each aligned to the pointer size).
/// Kept free of P/Invoke so it can be tested with hand-made buffers.
/// </summary>
public sealed class RawInputParser
{
    public const uint TypeMouse = 0, TypeKeyboard = 1, TypeHid = 2;

    private readonly int _ptr;
    private readonly int _header;
    private readonly HashSet<IntPtr> _seenThisWake = new();

    public RawInputParser(int pointerSize = 0)
    {
        _ptr = pointerSize == 0 ? IntPtr.Size : pointerSize;
        _header = 8 + 2 * _ptr;
    }

    public int HeaderSize => _header;

    /// <summary>Starts a new wake-up of the capture thread: every device's first report after this is not batched.</summary>
    public void BeginWake() => _seenThisWake.Clear();

    /// <summary>Parses <paramref name="count"/> consecutive blocks (pointer-size aligned) and appends the events.</summary>
    /// <returns>Number of bytes consumed.</returns>
    public int ParseBlocks(ReadOnlySpan<byte> buffer, int count, long ticks, Func<InputKind, bool>? accept, List<InputEvent> output)
    {
        int offset = 0;
        for (int i = 0; i < count && offset + _header <= buffer.Length; i++)
        {
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(offset + 4));
            if (size < _header || offset + size > buffer.Length) break;
            ParseOne(buffer.Slice(offset, (int)size), ticks, accept, output);
            offset += Align((int)size);
        }
        return offset;
    }

    public void ParseOne(ReadOnlySpan<byte> block, long ticks, Func<InputKind, bool>? accept, List<InputEvent> output)
    {
        if (block.Length < _header) return;
        uint type = BinaryPrimitives.ReadUInt32LittleEndian(block);
        IntPtr device = _ptr == 8
            ? (IntPtr)BinaryPrimitives.ReadInt64LittleEndian(block.Slice(8))
            : (IntPtr)BinaryPrimitives.ReadInt32LittleEndian(block.Slice(8));
        var data = block.Slice(_header);

        var e = new InputEvent { Ticks = ticks, Device = device };
        switch (type)
        {
            case TypeMouse when data.Length >= 24:
                e.Kind = InputKind.Mouse;
                ushort mouseFlags = BinaryPrimitives.ReadUInt16LittleEndian(data);
                e.Absolute = (mouseFlags & 1) != 0;
                e.ButtonFlags = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(4));
                e.WheelDelta = BinaryPrimitives.ReadInt16LittleEndian(data.Slice(6));
                e.Dx = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(12));
                e.Dy = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(16));
                break;
            case TypeKeyboard when data.Length >= 16:
                e.Kind = InputKind.Keyboard;
                e.MakeCode = BinaryPrimitives.ReadUInt16LittleEndian(data);
                e.KeyFlags = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(2));
                e.VKey = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(6));
                break;
            case TypeHid when data.Length >= 8:
                e.Kind = InputKind.Hid;
                e.HidReportSize = BinaryPrimitives.ReadInt32LittleEndian(data);
                e.HidReportCount = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(4));
                int len = Math.Min(e.HidReportSize, data.Length - 8);
                if (len > 0) e.HidData = data.Slice(8, len).ToArray();
                break;
            default:
                return;
        }

        if (accept != null && !accept(e.Kind)) return;
        e.Batched = !_seenThisWake.Add(device);
        output.Add(e);
    }

    private int Align(int size) => (size + _ptr - 1) & ~(_ptr - 1);
}
