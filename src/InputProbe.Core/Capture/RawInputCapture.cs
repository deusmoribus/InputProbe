using System.Diagnostics;
using System.Runtime.InteropServices;
using InputProbe.Core.Native;

namespace InputProbe.Core.Capture;

/// <summary>
/// Receives Raw Input on a dedicated high-priority thread with a message-only window and stamps every report
/// with <see cref="Stopwatch.GetTimestamp"/>. Consumers pull events with <see cref="Drain"/>.
/// </summary>
/// <remarks>
/// Mice and game controllers are received even while the app is in the background (RIDEV_INPUTSINK).
/// The keyboard is registered only while <see cref="KeyboardEnabled"/> is set, and its reports are kept only
/// while this process owns the foreground window, so nothing typed into other programs is ever recorded.
/// </remarks>
public sealed unsafe class RawInputCapture : IDisposable
{
    private const uint MsgSetKeyboard = Win32.WM_APP + 1;
    private const uint MsgStop = Win32.WM_APP + 2;
    private const int MaxPending = 4_000_000;
    private const int MaxBuffer = 4 * 1024 * 1024;
    private const int MaxDrainsPerWake = 64;

    private readonly object _lock = new();
    private List<InputEvent> _pending = new(16384);
    private readonly List<InputEvent> _scratch = new(1024);
    private readonly RawInputParser _parser = new();
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new();
    private readonly uint _pid = (uint)Environment.ProcessId;
    private Win32.WndProc? _wndProc;
    private IntPtr _hwnd;
    private readonly string _className = "InputProbeRaw_" + Guid.NewGuid().ToString("N");
    private byte[] _buffer = new byte[64 * 1024];
    private volatile bool _keyboard;
    private volatile bool _disposed;
    private long _dropped, _bufferErrors, _bufferGrowths;

    public event Action? DevicesChanged;

    public RawInputCapture()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "RawInput capture", Priority = ThreadPriority.Highest };
        _thread.Start();
        _ready.Wait(TimeSpan.FromSeconds(5));
    }

    public string? StartupError { get; private set; }

    /// <summary>Reports thrown away because the consumer stopped draining (the app froze). Never reset.</summary>
    public long DroppedEvents => Interlocked.Read(ref _dropped);

    /// <summary>Times GetRawInputBuffer failed even with the largest buffer. The reports stay in Windows' queue and
    /// arrive later, but late, so a run during which this grew has unreliable timing. Never reset.</summary>
    public long BufferErrors => Interlocked.Read(ref _bufferErrors);

    /// <summary>Times the drain buffer had to grow (diagnostics only).</summary>
    public long BufferGrowths => Interlocked.Read(ref _bufferGrowths);

    /// <summary>True while the capture thread runs; false after <see cref="Dispose"/> has finished it.</summary>
    public bool IsRunning => _thread.IsAlive;

    public bool KeyboardEnabled
    {
        get => _keyboard;
        set
        {
            if (_keyboard == value) return;
            _keyboard = value;
            if (_hwnd != IntPtr.Zero) Win32.PostMessage(_hwnd, MsgSetKeyboard, value ? 1 : 0, IntPtr.Zero);
        }
    }

    /// <summary>Moves all events received since the last call into <paramref name="into"/>.</summary>
    public void Drain(List<InputEvent> into)
    {
        List<InputEvent> taken;
        lock (_lock)
        {
            if (_pending.Count == 0) return;
            taken = _pending;
            _pending = new List<InputEvent>(Math.Max(1024, taken.Count));
        }
        into.AddRange(taken);
    }

    private void Run()
    {
        uint taskIndex = 0;
        IntPtr mmcss = IntPtr.Zero;
        bool classRegistered = false;
        try
        {
            try { mmcss = Win32.AvSetMmThreadCharacteristics("Games", ref taskIndex); } catch { /* optional */ }
            try
            {
                _wndProc = WndProc;
                var wc = new Win32.WNDCLASSEX
                {
                    Size = (uint)Marshal.SizeOf<Win32.WNDCLASSEX>(),
                    WndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
                    Instance = Win32.GetModuleHandle(null),
                    ClassName = _className,
                };
                if (Win32.RegisterClassEx(ref wc) == 0) throw new InvalidOperationException("RegisterClassEx failed: " + Marshal.GetLastWin32Error());
                classRegistered = true;
                _hwnd = Win32.CreateWindowEx(0, _className, "InputProbe raw input", 0, 0, 0, 0, 0, Win32.HWND_MESSAGE, IntPtr.Zero, wc.Instance, IntPtr.Zero);
                if (_hwnd == IntPtr.Zero) throw new InvalidOperationException("CreateWindowEx failed: " + Marshal.GetLastWin32Error());
                Register(keyboard: false);
            }
            catch (Exception ex)
            {
                StartupError = ex.Message;
                return;
            }
            finally
            {
                _ready.Set();
            }

            // Dispose may have run before the window existed; then there is nobody to post MsgStop to.
            if (_disposed) return;
            while (Win32.GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
            {
                Win32.TranslateMessage(ref msg);
                Win32.DispatchMessage(ref msg);
            }
        }
        finally
        {
            if (_hwnd != IntPtr.Zero)
            {
                Unregister();
                Win32.DestroyWindow(_hwnd);
                _hwnd = IntPtr.Zero;
            }
            if (classRegistered) Win32.UnregisterClass(_className, Win32.GetModuleHandle(null));
            if (mmcss != IntPtr.Zero) Win32.AvRevertMmThreadCharacteristics(mmcss);
        }
    }

    private static readonly (ushort Page, ushort Usage)[] Usages = { (0x01, 0x02), (0x01, 0x04), (0x01, 0x05), (0x01, 0x06) };

    private void Register(bool keyboard)
    {
        uint sink = Win32.RIDEV_INPUTSINK | Win32.RIDEV_DEVNOTIFY;
        var list = new List<Win32.RAWINPUTDEVICE>
        {
            new() { UsagePage = 0x01, Usage = 0x02, Flags = sink, Target = _hwnd }, // mouse
            new() { UsagePage = 0x01, Usage = 0x04, Flags = sink, Target = _hwnd }, // joystick
            new() { UsagePage = 0x01, Usage = 0x05, Flags = sink, Target = _hwnd }, // gamepad
        };
        list.Add(keyboard
            ? new() { UsagePage = 0x01, Usage = 0x06, Flags = Win32.RIDEV_INPUTSINK, Target = _hwnd }
            : new() { UsagePage = 0x01, Usage = 0x06, Flags = Win32.RIDEV_REMOVE, Target = IntPtr.Zero });
        var arr = list.ToArray();
        if (!Win32.RegisterRawInputDevices(arr, (uint)arr.Length, (uint)Marshal.SizeOf<Win32.RAWINPUTDEVICE>()))
        {
            // Removing a keyboard registration that never existed fails; register the rest alone then.
            var rest = arr.Take(3).ToArray();
            Win32.RegisterRawInputDevices(rest, (uint)rest.Length, (uint)Marshal.SizeOf<Win32.RAWINPUTDEVICE>());
        }
    }

    /// <summary>Removes every registration before the window goes away. One at a time: removing one that was never
    /// registered (the keyboard) fails and would fail the whole call.</summary>
    private static void Unregister()
    {
        foreach (var (page, usage) in Usages)
        {
            var one = new[] { new Win32.RAWINPUTDEVICE { UsagePage = page, Usage = usage, Flags = Win32.RIDEV_REMOVE, Target = IntPtr.Zero } };
            Win32.RegisterRawInputDevices(one, 1, (uint)Marshal.SizeOf<Win32.RAWINPUTDEVICE>());
        }
    }

    private bool Accept(InputKind kind)
    {
        if (kind != InputKind.Keyboard) return true;
        if (!_keyboard) return false;
        Win32.GetWindowThreadProcessId(Win32.GetForegroundWindow(), out uint pid);
        return pid == _pid;
    }

    private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case Win32.WM_INPUT:
                OnInput(lParam);
                break; // DefWindowProc must still run for WM_INPUT so Windows can clean up.
            case Win32.WM_INPUT_DEVICE_CHANGE:
                try { DevicesChanged?.Invoke(); } catch { }
                return IntPtr.Zero;
            case MsgSetKeyboard:
                Register(wParam != IntPtr.Zero);
                return IntPtr.Zero;
            case MsgStop:
                Win32.PostQuitMessage(0); // ends GetMessage on this thread; cleanup runs in Run's finally
                return IntPtr.Zero;
        }
        return Win32.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private void OnInput(IntPtr hRawInput)
    {
        long now = Stopwatch.GetTimestamp();
        _scratch.Clear();
        _parser.BeginWake();
        uint header = (uint)_parser.HeaderSize;

        // The report this message belongs to.
        uint size = 0;
        Win32.GetRawInputData(hRawInput, Win32.RID_INPUT, null, ref size, header);
        if (size > 0)
        {
            EnsureBuffer((int)size);
            fixed (byte* p = _buffer)
            {
                if (Win32.GetRawInputData(hRawInput, Win32.RID_INPUT, p, ref size, header) == size)
                    _parser.ParseOne(new ReadOnlySpan<byte>(p, (int)size), now, Accept, _scratch);
            }
        }

        // Everything else already queued is drained now. It did not arrive at this timestamp, whichever device it
        // came from, so all of it is marked batched and left out of the interval statistics.
        for (int drains = 0; drains < MaxDrainsPerWake; drains++)
        {
            uint cb = (uint)_buffer.Length;
            uint count;
            fixed (byte* p = _buffer)
            {
                count = Win32.GetRawInputBuffer(p, ref cb, header);
                if (count != 0 && count != uint.MaxValue)
                    _parser.ParseBlocks(new ReadOnlySpan<byte>(p, _buffer.Length), (int)count, now, Accept, _scratch, buffered: true);
            }
            if (count == 0) break;
            if (count == uint.MaxValue)
            {
                // The next queued report does not fit: ask for its size, grow and try again.
                if (!GrowForNextReport(header)) { Interlocked.Increment(ref _bufferErrors); break; }
            }
        }

        if (_scratch.Count == 0) return;
        lock (_lock)
        {
            if (_pending.Count + _scratch.Count > MaxPending) { Interlocked.Add(ref _dropped, _scratch.Count); return; }
            _pending.AddRange(_scratch);
        }
    }

    private bool GrowForNextReport(uint header)
    {
        uint need = 0;
        Win32.GetRawInputBuffer(null, ref need, header);
        // A size that already fits means the failure was not about room: growing would not help.
        if (need == 0 || need <= _buffer.Length || need > MaxBuffer) return false;
        // Room for the report plus a few more, as GetRawInputBuffer returns as many whole reports as fit.
        long wanted = Math.Max((long)_buffer.Length * 2, (long)need * 8);
        _buffer = new byte[(int)Math.Min(wanted, MaxBuffer)];
        Interlocked.Increment(ref _bufferGrowths);
        return true;
    }

    private void EnsureBuffer(int size)
    {
        if (_buffer.Length < size) _buffer = new byte[Math.Max(size, _buffer.Length * 2)];
    }

    /// <summary>Stops the capture thread and waits for it to unregister and destroy its window.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_hwnd != IntPtr.Zero) Win32.PostMessage(_hwnd, MsgStop, IntPtr.Zero, IntPtr.Zero);
        // The thread signals _ready once at startup; dispose it only when the thread surely cannot touch it again.
        if (_thread.Join(TimeSpan.FromSeconds(2))) _ready.Dispose();
    }
}
