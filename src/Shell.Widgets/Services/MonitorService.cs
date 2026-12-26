using System.Runtime.InteropServices;
using System.Windows;

namespace Shell.Widgets.Services;

public sealed record MonitorInfoModel(
    string DeviceName,
    bool IsPrimary,
    Rect BoundsDip,
    Rect WorkAreaDip,
    double DpiScale);

/// <summary>
/// Enumerates connected monitors and converts their bounds and work areas into DIPs.
/// </summary>
public static class MonitorService
{
    private const uint MonitorDefaultToPrimary = 1;
    private const int MdtEffectiveDpi = 0;

    public static IReadOnlyList<MonitorInfoModel> GetMonitors()
    {
        var monitors = new List<MonitorInfoModel>();

        EnumDisplayMonitors(
            IntPtr.Zero,
            IntPtr.Zero,
            (IntPtr hMonitor, IntPtr _, ref NativeRect _, IntPtr _) =>
            {
                var info = new MonitorInfoEx();
                info.Size = Marshal.SizeOf<MonitorInfoEx>();
                if (GetMonitorInfoW(hMonitor, ref info))
                {
                    double scale = GetDpiScale(hMonitor);
                    Rect bounds = ToDipRect(info.Monitor, scale);
                    Rect workArea = ToDipRect(info.Work, scale);
                    bool isPrimary = (info.Flags & MonitorDefaultToPrimary) != 0;
                    monitors.Add(new MonitorInfoModel(info.DeviceName, isPrimary, bounds, workArea, scale));
                }

                return true;
            },
            IntPtr.Zero);

        if (monitors.Count == 0)
        {
            Rect workArea = SystemParameters.WorkArea;
            var primaryBounds = new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
            monitors.Add(new MonitorInfoModel(@"\\.\DISPLAY1", true, primaryBounds, workArea, 1.0));
        }

        return monitors;
    }

    public static MonitorInfoModel ResolveMonitor(IReadOnlyList<MonitorInfoModel> monitors, string? deviceName)
    {
        if (!string.IsNullOrWhiteSpace(deviceName))
        {
            MonitorInfoModel? match = monitors.FirstOrDefault(
                m => string.Equals(m.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match;
            }
        }

        return monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors[0];
    }

    public static Rect GetVirtualScreenDipBounds(IReadOnlyList<MonitorInfoModel> monitors)
    {
        if (monitors.Count == 0)
        {
            return new Rect(0, 0, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        }

        double left = monitors.Min(m => m.BoundsDip.Left);
        double top = monitors.Min(m => m.BoundsDip.Top);
        double right = monitors.Max(m => m.BoundsDip.Right);
        double bottom = monitors.Max(m => m.BoundsDip.Bottom);
        return new Rect(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
    }

    public static (double X, double Y, double W, double H) ClampToWorkArea(
        double x,
        double y,
        double w,
        double h,
        Rect workAreaDip,
        double minWidth = 160,
        double minHeight = 100)
    {
        double clampedW = Math.Clamp(w, minWidth, Math.Max(minWidth, workAreaDip.Width));
        double clampedH = Math.Clamp(h, minHeight, Math.Max(minHeight, workAreaDip.Height));
        double maxX = Math.Max(0, workAreaDip.Width - clampedW);
        double maxY = Math.Max(0, workAreaDip.Height - clampedH);
        double clampedX = Math.Clamp(x, 0, maxX);
        double clampedY = Math.Clamp(y, 0, maxY);
        return (clampedX, clampedY, clampedW, clampedH);
    }

    private static Rect ToDipRect(NativeRect r, double scale)
    {
        return new Rect(
            r.Left / scale,
            r.Top / scale,
            (r.Right - r.Left) / scale,
            (r.Bottom - r.Top) / scale);
    }

    private static double GetDpiScale(IntPtr hMonitor)
    {
        try
        {
            if (GetDpiForMonitor(hMonitor, MdtEffectiveDpi, out uint dpiX, out _) == 0 && dpiX >= 96)
            {
                return dpiX / 96.0;
            }
        }
        catch
        {
            // Fall back to 96 DPI if shcore is unavailable.
        }

        return 1.0;
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref NativeRect lprcMonitor, IntPtr dwData);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MonitorInfoEx lpmi);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
    }
}
