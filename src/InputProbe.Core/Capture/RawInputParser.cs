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
    /// <param name="buffered">The blocks came from GetRawInputBuffer: they were already queued, so none of them
    /// arrived at <paramref name="ticks"/> and all are marked batched, whichever device sent them.</param>
    /// <returns>Number of bytes consumed.</returns>
    public int ParseBlocks(ReadOnlySpan<byte> buffer, int count, long ticks, Func<InputKind, bool>? accept, List<InputEvent> output, bool buffered = false)
    {
        int offset = 0;
        for (int i = 0; i < count && offset + _header <= buffer.Length; i++)
        {
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(offset + 4));
            if (size < _header || offset + size > buffer.Length) break;
            ParseOne(buffer.Slice(offset, (int)size), ticks, accept, output, buffered);
            offset += Align((int)size);
        }
        return offset;
    }

    /// <summary>Parses one RAWINPUT block. A HID block with several reports (RAWHID.dwCount &gt; 1) gives one event
    /// per report; they share the timestamp, so every report after the first is batched.</summary>
    public void ParseOne(ReadOnlySpan<byte> block, long ticks, Func<InputKind, bool>? accept, List<InputEvent> output, bool buffered = false)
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
                if (accept != null && !accept(e.Kind)) return;
                ParseHid(e, data, buffered, output);
                return;
            default:
                return;
        }

        if (accept != null && !accept(e.Kind)) return;
        Add(e, buffered, output);
    }

    private void ParseHid(InputEvent e, ReadOnlySpan<byte> data, bool buffered, List<InputEvent> output)
    {
        int size = BinaryPrimitives.ReadInt32LittleEndian(data);
        int count = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(4));
        var reports = data.Slice(8);
        e.HidReportSize = size;
        e.HidReportCount = count;
        // Only whole reports that are really in the block; a header claiming more is not trusted.
        int whole = size > 0 ? Math.Min(Math.Max(count, 0), reports.Length / size) : 0;
        if (whole == 0)
        {
            // Nothing decodable (empty or truncated report): still one report for the timing statistics.
            int len = Math.Min(Math.Max(size, 0), reports.Length);
            if (len > 0) e.HidData = reports.Slice(0, len).ToArray();
            Add(e, buffered, output);
            return;
        }
        for (int k = 0; k < whole; k++)
        {
            var one = e;
            one.HidReportIndex = k;
            one.HidData = reports.Slice(k * size, size).ToArray();
            Add(one, buffered, output);
        }
    }

    private void Add(InputEvent e, bool buffered, List<InputEvent> output)
    {
        // Mark the device as seen even for buffered reports, so the order of the checks cannot matter.
        bool repeat = !_seenThisWake.Add(e.Device);
        e.Batched = buffered || repeat;
        output.Add(e);
    }

    private int Align(int size) => (size + _ptr - 1) & ~(_ptr - 1);
}
