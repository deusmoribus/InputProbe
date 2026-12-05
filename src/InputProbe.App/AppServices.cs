using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using InputProbe.Core.Capture;
using InputProbe.Core.Export;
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

    private readonly Dictionary<IntPtr, Queue<long>> _live = new();
    private readonly SynchronizationContext _ui;

    public AppServices()
    {
        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        Capture = new RawInputCapture();
        Poller = new XInputPoller { Enabled = false };
        Capture.DevicesChanged += () => _ui.Post(_ => RefreshDevices(), null);
        RefreshDevices();
    }

    public static string Version =>
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    public void RefreshDevices()
    {
        try { Devices = DeviceEnumerator.List(); } catch { Devices = Array.Empty<DeviceInfo>(); }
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
        "InputProbe", Version, test, DateTimeOffset.Now,
        device?.Name ?? deviceLabel ?? "", device?.VidPid ?? "", device?.Connection.ToString() ?? "",
        Environment.OSVersion.VersionString);

    // ---------- settings: the only file InputProbe writes on its own ----------
    private static string SettingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "InputProbe", "settings.json");

    private sealed record Settings(string Lang);

    public static void LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return;
            var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsPath));
            if (s != null && Enum.TryParse<Lang>(s.Lang, out var lang)) L.Current = lang;
        }
        catch { /* defaults */ }
    }

    public static void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new Settings(L.Current.ToString())));
        }
        catch { /* not important */ }
    }

    public void Dispose()
    {
        Poller.Dispose();
        Capture.Dispose();
    }
}
