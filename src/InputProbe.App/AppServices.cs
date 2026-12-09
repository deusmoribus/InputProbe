using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using InputProbe.Core.Capture;
using InputProbe.Core.Export;
using InputProbe.Core.History;
using InputProbe.App.Ui;
using InputProbe.Core.Localization;

namespace InputProbe.App;

/// <summary>Shared state: the capture threads, the device list, live report rates and settings.</summary>
public sealed class AppServices : IDisposable
{
    public RawInputCapture Capture { get; }
    public XInputPoller Poller { get; }
    public long Freq { get; } = Stopwatch.Frequency;
    public IReadOnlyList<DeviceInfo> Devices { get; private set; } = Array.Empty<DeviceInfo>();
    public IntPtr LastMovedMouse { get; private set; }
    public event Action? DevicesChanged;

    /// <summary>Local run history (on this PC only). Off → finished runs are not saved.</summary>
    public HistoryStore History { get; } = new(HistoryStore.DefaultFolder);
    public static bool HistoryEnabled { get; set; } = true;
    public event Action? HistoryChanged;

    private readonly Dictionary<IntPtr, HidGamepadDecoder?> _hid = new();

    /// <summary>The HID decoder of a controller (created once per device; null if its sticks cannot be read).</summary>
    public HidGamepadDecoder? HidDecoder(IntPtr device)
    {
        if (!_hid.TryGetValue(device, out var d)) _hid[device] = d = HidGamepadDecoder.Create(device);
        return d;
    }

    /// <summary>Saves a finished run to History if it is on. Returns true when saved.</summary>
    public bool Record(ExportHeader header, object result)
    {
        if (!HistoryEnabled) return false;
        try { History.Add(header, result); HistoryChanged?.Invoke(); return true; }
        catch { return false; }
    }

    public void NotifyHistoryChanged() => HistoryChanged?.Invoke();

    private readonly Dictionary<IntPtr, Queue<long>> _live = new();
    private readonly SynchronizationContext _ui;

    public AppServices()
    {
        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        Capture = new RawInputCapture();
        Poller = new XInputPoller { Enabled = false };
        // Plugging in one receiver adds several interfaces, each with its own notification: list the devices once
        // after they have settled, not once per notification.
        _deviceTimer.Tick += (_, _) => { _deviceTimer.Stop(); RefreshDevices(); };
        Capture.DevicesChanged += () => _ui.Post(_ => { _deviceTimer.Stop(); _deviceTimer.Start(); }, null);
        RefreshDevices();
    }

    private readonly System.Windows.Forms.Timer _deviceTimer = new() { Interval = 150 };

    public static string Version =>
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    public void RefreshDevices()
    {
        try { Devices = DeviceEnumerator.List(); } catch { Devices = Array.Empty<DeviceInfo>(); }
        // Forget decoders and rate counters of devices that are gone (handles are not reused while we watch,
        // but the maps should not grow with every reconnect).
        var present = Devices.Select(d => d.Handle).ToHashSet();
        foreach (var gone in _hid.Keys.Where(h => !present.Contains(h)).ToList()) _hid.Remove(gone);
        foreach (var gone in _live.Keys.Where(h => !present.Contains(h)).ToList()) _live.Remove(gone);
        DevicesChanged?.Invoke();
    }

    public DeviceInfo? Find(IntPtr handle) => Devices.FirstOrDefault(d => d.Handle == handle);

    public string NameOf(IntPtr handle) => Find(handle)?.Display ?? $"0x{handle.ToInt64():X}";

    /// <summary>Feeds every drained event to the live rate counters.</summary>
    public void Observe(List<InputEvent> events)
    {
        foreach (var e in events)
        {
            if (e.Device == IntPtr.Zero) continue; // synthetic input (SendInput) has no device
            if (!_live.TryGetValue(e.Device, out var q)) _live[e.Device] = q = new Queue<long>();
            q.Enqueue(e.Ticks);
            if (e.Kind == InputKind.Mouse && e.HasMotion) LastMovedMouse = e.Device;
        }
    }

    /// <summary>Reports received from the device during the last second.</summary>
    public int LiveRate(IntPtr device)
    {
        if (!_live.TryGetValue(device, out var q)) return 0;
        long cutoff = Stopwatch.GetTimestamp() - Freq;
        while (q.Count > 0 && q.Peek() < cutoff) q.Dequeue();
        return q.Count;
    }

    public ExportHeader Header(string test, DeviceInfo? device, string? deviceLabel = null) => new(
        "InputProbe", Version, test, DateTimeOffset.UtcNow, // UTC: exported files must not reveal the time zone
        device?.Name ?? deviceLabel ?? "", device?.VidPid ?? "", device?.Connection.ToString() ?? "",
        Environment.OSVersion.VersionString);

    // ---------- settings: the only file InputProbe writes on its own ----------
    private static string SettingsPath => Path.Combine(InputProbe.Core.DataFolder.Root, "settings.json"); // %AppData%\InputProbe, or next to the exe in portable mode

    private sealed record Settings(string Lang, bool? History = null, string? Theme = null, bool? Guides = null, Dictionary<string, int>? Dpi = null);

    // True DPI measured per mouse model (VID:PID — no serial, no name), so speed tests can show m/s after a restart.
    private static readonly Dictionary<string, int> _dpi = new(StringComparer.OrdinalIgnoreCase);

    public static double? SavedDpi(string vidPid) =>
        !string.IsNullOrEmpty(vidPid) && _dpi.TryGetValue(vidPid, out int v) && v > 0 ? v : null;

    public static void RememberDpi(string vidPid, double cpi)
    {
        if (string.IsNullOrEmpty(vidPid) || !(cpi > 0)) return;
        _dpi[vidPid] = (int)Math.Round(cpi);
        SaveSettings();
    }

    public static void LoadSettings()
    {
        Theme.Set(ThemeMode.System);
        try
        {
            if (!File.Exists(SettingsPath)) return;
            var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsPath));
            if (s != null && Enum.TryParse<Lang>(s.Lang, out var lang)) L.Current = lang;
            if (s?.History is bool h) HistoryEnabled = h;
            if (s?.Guides is bool g) HelpPanel.ExpandedDefault = g;
            if (s?.Dpi != null) foreach (var (k, v) in s.Dpi) if (v > 0 && v < 100_000) _dpi[k] = v;
            if (s?.Theme != null && Enum.TryParse<ThemeMode>(s.Theme, out var t)) Theme.Set(t);
        }
        catch { /* defaults */ }
    }

    public static void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new Settings(L.Current.ToString(), HistoryEnabled, Theme.Mode.ToString(), HelpPanel.ExpandedDefault, _dpi.Count > 0 ? new(_dpi) : null)));
        }
        catch { /* not important */ }
    }

    public void Dispose()
    {
        _deviceTimer.Dispose();
        Poller.Dispose();
        Capture.Dispose();
    }
}
