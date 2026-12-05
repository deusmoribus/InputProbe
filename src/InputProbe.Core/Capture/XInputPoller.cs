using System.Diagnostics;
using InputProbe.Core.Native;

namespace InputProbe.Core.Capture;

public struct PadState
{
    public ushort Buttons;
    public byte LeftTrigger, RightTrigger;
    public short LX, LY, RX, RY;
}

public struct XInputSample
{
    public long Ticks;
    public int Slot;
    public uint Packet;
    public PadState State;
}

/// <summary>
/// Polls XInput. Unlike Raw Input HID, XInput also sees virtual pads (Steam Input, DS4Windows, ViGEm), so their
/// update rate and stick quality can be measured too. A sample is recorded each time a slot's packet number
/// changes, i.e. each time the pad reported a new state.
/// </summary>
/// <remarks>
/// In <see cref="Precise"/> mode the thread spins on the connected slots, which costs one CPU core while a test
/// runs. Timing of XInput is limited by the driver path and the poll itself; results are labelled accordingly.
/// </remarks>
public sealed class XInputPoller : IDisposable
{
    private const uint ErrorNotConnected = 1167;

    private readonly Thread _thread;
    private readonly object _lock = new();
    private List<XInputSample> _pending = new();
    private readonly PadState[] _latest = new PadState[4];
    private readonly bool[] _connected = new bool[4];
    private readonly uint[] _packet = new uint[4];
    private volatile bool _stop;
    private volatile bool _precise;
    private volatile bool _record;
    private volatile bool _enabled = true;

    public XInputPoller()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "XInput poll", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public string? Error { get; private set; }

    /// <summary>Spin-poll for precise timing (one core busy). Off: about 250 polls per second for the live view.</summary>
    public bool Precise { get => _precise; set => _precise = value; }

    /// <summary>When set, every packet change is queued for <see cref="Drain"/>.</summary>
    public bool Recording { get => _record; set => _record = value; }

    /// <summary>Pauses polling entirely (when no controller page is open).</summary>
    public bool Enabled { get => _enabled; set => _enabled = value; }

    public bool IsConnected(int slot) { lock (_lock) return _connected[slot]; }
    public PadState Latest(int slot) { lock (_lock) return _latest[slot]; }

    public void Drain(List<XInputSample> into)
    {
        List<XInputSample> taken;
        lock (_lock)
        {
            if (_pending.Count == 0) return;
            taken = _pending;
            _pending = new List<XInputSample>(taken.Count);
        }
        into.AddRange(taken);
    }

    private void Run()
    {
        long lastScan = 0;
        long scanEvery = Stopwatch.Frequency; // re-check disconnected slots once a second: the call is slow for them
        try
        {
            while (!_stop)
            {
                if (!_enabled) { Thread.Sleep(50); continue; }
                long now = Stopwatch.GetTimestamp();
                bool scan = now - lastScan > scanEvery;
                if (scan) lastScan = now;

                for (int slot = 0; slot < 4; slot++)
                {
                    bool connected;
                    lock (_lock) connected = _connected[slot];
                    if (!connected && !scan) continue;

                    uint r = Win32.XInputGetState((uint)slot, out var st);
                    long t = Stopwatch.GetTimestamp();
                    if (r != Win32.ERROR_SUCCESS)
                    {
                        if (r == ErrorNotConnected) lock (_lock) _connected[slot] = false;
                        continue;
                    }

                    var s = new PadState
                    {
                        Buttons = st.Gamepad.Buttons, LeftTrigger = st.Gamepad.LeftTrigger, RightTrigger = st.Gamepad.RightTrigger,
                        LX = st.Gamepad.ThumbLX, LY = st.Gamepad.ThumbLY, RX = st.Gamepad.ThumbRX, RY = st.Gamepad.ThumbRY,
                    };
                    lock (_lock)
                    {
                        bool changed = !_connected[slot] || st.PacketNumber != _packet[slot];
                        _connected[slot] = true;
                        _latest[slot] = s;
                        if (changed)
                        {
                            _packet[slot] = st.PacketNumber;
                            if (_record) _pending.Add(new XInputSample { Ticks = t, Slot = slot, Packet = st.PacketNumber, State = s });
                        }
                    }
                }

                if (_precise) Thread.SpinWait(30);
                else Thread.Sleep(4);
            }
        }
        catch (DllNotFoundException ex) { Error = ex.Message; }
        catch (EntryPointNotFoundException ex) { Error = ex.Message; }
    }

    public void Dispose()
    {
        _stop = true;
        _thread.Join(500);
    }
}
