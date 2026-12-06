using InputProbe.Core.Analysis;
using InputProbe.Core.Native;
using Microsoft.Win32;

namespace InputProbe.Core.SystemInfo;

/// <summary>
/// A Windows setting that can matter for input or measurements. Value is what Windows reports; the key leads to
/// the explanation and to where the user can change it. InputProbe never changes any of these.
/// </summary>
/// <param name="Shared">What a copied report shows instead of <paramref name="Value"/> when the value may be personal
/// (a power plan the user named), or null to show the value.</param>
public sealed record Check(string Id, string Value, NoteLevel Level, string? Shared = null);

public static unsafe class SystemChecks
{
    private static readonly Guid SubUsb = new("2a737441-1930-4402-8d77-b2bebba308a3");
    private static readonly Guid UsbSuspend = new("48e6b7a6-50f5-4782-a5d4-53bb8f07e226");
    private static readonly Guid PlanSaver = new("a1841308-3541-4fab-bc81-f71556f20b4a");
    private static readonly Guid PlanBalanced = new("381b4222-f694-41f0-9685-ff5bb260df2e");
    private static readonly Guid PlanHigh = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    private static readonly Guid PlanUltimate = new("e9a42b02-d5df-448d-aa00-03f14749eb61");

    public static List<Check> Run()
    {
        var list = new List<Check>();
        void Add(Func<Check?> f) { try { if (f() is { } c) list.Add(c); } catch { /* a check that cannot be read is skipped */ } }

        Add(PointerPrecision);
        Add(PointerSpeed);
        Add(Battery);
        Add(PowerPlan);
        Add(UsbSelectiveSuspend);
        Add(GameMode);
        Add(GpuScheduling);
        Add(MemoryIntegrity);
        Add(TimerResolution);
        Add(RefreshRate);
        return list;
    }

    private static Check PointerPrecision()
    {
        int* v = stackalloc int[3];
        Win32.SystemParametersInfo(Win32.SPI_GETMOUSE, 0, v, 0);
        bool on = v[2] != 0;
        return new("pointer-precision", on ? "On" : "Off", on ? NoteLevel.Warning : NoteLevel.Good);
    }

    private static Check PointerSpeed()
    {
        int speed = 0;
        Win32.SystemParametersInfo(Win32.SPI_GETMOUSESPEED, 0, &speed, 0);
        return new("pointer-speed", $"{speed} / 20", speed == 10 ? NoteLevel.Good : NoteLevel.Info);
    }

    private static Check? Battery()
    {
        if (!Win32.GetSystemPowerStatus(out var s) || s.BatteryFlag == 128 || s.BatteryFlag == 255) return null; // no battery
        bool onBattery = s.ACLineStatus == 0;
        return new("battery", onBattery ? "Battery" : "AC power", onBattery ? NoteLevel.Warning : NoteLevel.Good);
    }

    private static Check? PowerPlan()
    {
        if (Win32.PowerGetActiveScheme(IntPtr.Zero, out var p) != 0) return null;
        try
        {
            var g = *(Guid*)p;
            uint size = 0;
            Win32.PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, null, ref size);
            string name = g.ToString();
            if (size > 0)
            {
                byte* buf = stackalloc byte[(int)size];
                if (Win32.PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, buf, ref size) == 0)
                    name = new string((char*)buf).TrimEnd('\0');
            }
            var level = g == PlanSaver ? NoteLevel.Warning : g == PlanHigh || g == PlanUltimate ? NoteLevel.Good : NoteLevel.Info;
            // A plan can carry a name the user typed; a copied report names only the standard plans.
            string shared = g == PlanSaver ? "Power saver" : g == PlanBalanced ? "Balanced" : g == PlanHigh ? "High performance"
                : g == PlanUltimate ? "Ultimate performance" : "Custom plan";
            return new("power-plan", name, level, shared);
        }
        finally { Win32.LocalFree(p); }
    }

    private static Check? UsbSelectiveSuspend()
    {
        if (Win32.PowerGetActiveScheme(IntPtr.Zero, out var p) != 0) return null;
        try
        {
            var g = *(Guid*)p;
            var sub = SubUsb; var set = UsbSuspend;
            bool onBattery = Win32.GetSystemPowerStatus(out var s) && s.ACLineStatus == 0;
            uint r = onBattery ? Win32.PowerReadDCValueIndex(IntPtr.Zero, ref g, ref sub, ref set, out uint v)
                               : Win32.PowerReadACValueIndex(IntPtr.Zero, ref g, ref sub, ref set, out v);
            if (r != 0) return null;
            return new("usb-suspend", v == 0 ? "Off" : "On", v == 0 ? NoteLevel.Good : NoteLevel.Info);
        }
        finally { Win32.LocalFree(p); }
    }

    private static Check GameMode()
    {
        // Missing value = Windows default, which is on.
        var v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\GameBar", "AutoGameModeEnabled", null);
        bool on = v is not int i || i != 0;
        return new("game-mode", on ? "On" : "Off", NoteLevel.Info);
    }

    private static Check? GpuScheduling()
    {
        var v = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", null);
        if (v is not int i) return new("gpu-scheduling", "Default", NoteLevel.Info);
        return new("gpu-scheduling", i == 2 ? "On" : "Off", NoteLevel.Info);
    }

    private static Check MemoryIntegrity()
    {
        var v = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", null);
        bool on = v is int i && i == 1;
        return new("memory-integrity", on ? "On" : "Off", NoteLevel.Info);
    }

    private static Check? TimerResolution()
    {
        if (Win32.NtQueryTimerResolution(out uint max, out uint min, out uint cur) != 0) return null;
        double ms = cur / 10000.0;
        return new("timer", $"{ms:0.###} ms", NoteLevel.Info);
    }

    private static Check? RefreshRate()
    {
        var dm = new Win32.DEVMODE { Size = (ushort)System.Runtime.InteropServices.Marshal.SizeOf<Win32.DEVMODE>() };
        if (!Win32.EnumDisplaySettings(null, -1, ref dm) || dm.DisplayFrequency <= 1) return null;
        return new("refresh-rate", $"{dm.DisplayFrequency} Hz", dm.DisplayFrequency >= 120 ? NoteLevel.Good : NoteLevel.Info);
    }
}
