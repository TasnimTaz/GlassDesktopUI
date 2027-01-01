using System.Runtime.InteropServices;
using System.Windows;

namespace Shell.Widgets.Services;

public sealed record MonitorInfoModel(
    string DeviceName,
    bool IsPrimary,
    Rect BoundsDip,
    Rect WorkAreaDip,
    double DpiScale);

/// <summary>Raw monitor rectangles as reported by Win32 (physical pixels) plus the monitor's DPI scale.</summary>
public sealed record RawMonitorInfo(
    string DeviceName,
    bool IsPrimary,
    Rect MonitorPixels,
    Rect WorkPixels,
    double DpiScale);

/// <summary>
/// Enumerates connected monitors and converts their bounds and work areas into DIPs.
/// </summary>
public static class MonitorService
{
    private readonly record struct MonitorDipSize(
        double Width,
        double Height,
        double WorkLeft,
        double WorkTop,
        double WorkWidth,
        double WorkHeight);

    private const uint MonitorDefaultToPrimary = 1;
    private const int MdtEffectiveDpi = 0;

    public static IReadOnlyList<MonitorInfoModel> GetMonitors()
    {
        var raw = new List<RawMonitorInfo>();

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
                    bool isPrimary = (info.Flags & MonitorDefaultToPrimary) != 0;
                    raw.Add(new RawMonitorInfo(
                        info.DeviceName,
                        isPrimary,
                        ToRect(info.Monitor),
                        ToRect(info.Work),
                        scale));
                }

                return true;
            },
            IntPtr.Zero);

        if (raw.Count == 0)
        {
            Rect workArea = SystemParameters.WorkArea;
            var primaryBounds = new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
            return new[] { new MonitorInfoModel(@"\\.\DISPLAY1", true, primaryBounds, workArea, 1.0) };
        }

        return ConvertRawMonitors(raw);
    }

    /// <summary>
    /// Converts raw physical monitor rectangles into a single shared DIP coordinate space.
    /// Each monitor's size is divided by its own DPI scale, but origins are derived by walking
    /// physical adjacency so mixed-scale monitors neither overlap nor leave gaps.
    /// </summary>
    public static IReadOnlyList<MonitorInfoModel> ConvertRawMonitors(IReadOnlyList<RawMonitorInfo> raw)
    {
        if (raw.Count == 0)
        {
            return Array.Empty<MonitorInfoModel>();
        }

        var sizes = new MonitorDipSize[raw.Count];
        for (int i = 0; i < raw.Count; i++)
        {
            double scale = Math.Max(0.01, raw[i].DpiScale);
            RawMonitorInfo m = raw[i];
            sizes[i] = new MonitorDipSize(
                m.MonitorPixels.Width / scale,
                m.MonitorPixels.Height / scale,
                (m.WorkPixels.Left - m.MonitorPixels.Left) / scale,
                (m.WorkPixels.Top - m.MonitorPixels.Top) / scale,
                m.WorkPixels.Width / scale,
                m.WorkPixels.Height / scale);
        }

        int primaryIndex = 0;
        for (int i = 0; i < raw.Count; i++)
        {
            if (raw[i].IsPrimary) { primaryIndex = i; break; }
        }

        var origins = new Dictionary<int, Point> { [primaryIndex] = new Point(0, 0) };
        for (int pass = 0; pass < raw.Count; pass++)
        {
            bool changed = false;
            foreach (int placedIndex in origins.Keys.ToList())
            {
                for (int i = 0; i < raw.Count; i++)
                {
                    if (origins.ContainsKey(i))
                    {
                        continue;
                    }

                    if (TryPlaceAdjacent(raw[placedIndex], sizes[placedIndex], origins[placedIndex], raw[i], sizes[i], out Point placed))
                    {
                        origins[i] = placed;
                        changed = true;
                    }
                }
            }

            if (!changed)
            {
                break;
            }
        }

        double primaryScale = Math.Max(0.01, raw[primaryIndex].DpiScale);
        MonitorInfoModel[] result = new MonitorInfoModel[raw.Count];
        for (int i = 0; i < raw.Count; i++)
        {
            Point origin = origins.TryGetValue(i, out Point known)
                ? known
                : new Point(
                    (raw[i].MonitorPixels.Left - raw[primaryIndex].MonitorPixels.Left) / primaryScale,
                    (raw[i].MonitorPixels.Top - raw[primaryIndex].MonitorPixels.Top) / primaryScale);

            result[i] = new MonitorInfoModel(
                raw[i].DeviceName,
                raw[i].IsPrimary,
                new Rect(origin.X, origin.Y, sizes[i].Width, sizes[i].Height),
                new Rect(origin.X + sizes[i].WorkLeft, origin.Y + sizes[i].WorkTop, sizes[i].WorkWidth, sizes[i].WorkHeight),
                raw[i].DpiScale);
        }

        return result;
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

    /// <summary>
    /// Picks the monitor that contains the largest portion of a window rectangle,
    /// so a widget dragged partly off-screen is clamped to the work area it is
    /// actually being dropped on rather than whichever monitor holds its center.
    /// </summary>
    public static MonitorInfoModel ResolveMonitorForRect(IReadOnlyList<MonitorInfoModel> monitors, Rect rect)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        if (monitors.Count == 0)
        {
            throw new ArgumentException("At least one monitor is required.", nameof(monitors));
        }

        MonitorInfoModel? best = null;
        double bestArea = 0;
        foreach (MonitorInfoModel monitor in monitors)
        {
            Rect intersection = Rect.Intersect(rect, monitor.WorkAreaDip);
            double area = intersection.IsEmpty ? 0 : intersection.Width * intersection.Height;
            if (area > bestArea)
            {
                bestArea = area;
                best = monitor;
            }
        }

        if (best is not null)
        {
            return best;
        }

        Point center = new(rect.Left + rect.Width / 2.0, rect.Top + rect.Height / 2.0);
        return monitors.FirstOrDefault(m => m.BoundsDip.Contains(center))
            ?? ResolveMonitor(monitors, null);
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
        double minWidth = 260,
        double minHeight = 160)
    {
        double clampedW = Math.Clamp(w, minWidth, Math.Max(minWidth, workAreaDip.Width));
        double clampedH = Math.Clamp(h, minHeight, Math.Max(minHeight, workAreaDip.Height));
        double maxX = Math.Max(0, workAreaDip.Width - clampedW);
        double maxY = Math.Max(0, workAreaDip.Height - clampedH);
        double clampedX = Math.Clamp(x, 0, maxX);
        double clampedY = Math.Clamp(y, 0, maxY);
        return (clampedX, clampedY, clampedW, clampedH);
    }

    private const double AlignmentTolerance = 2.0;

    private static bool TryPlaceAdjacent(
        RawMonitorInfo anchorRaw,
        MonitorDipSize anchorDip,
        Point anchorOrigin,
        RawMonitorInfo targetRaw,
        MonitorDipSize targetDip,
        out Point placed)
    {
        Rect a = anchorRaw.MonitorPixels;
        Rect b = targetRaw.MonitorPixels;
        double anchorScale = Math.Max(0.01, anchorRaw.DpiScale);
        bool verticalOverlap = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top) > AlignmentTolerance;
        bool horizontalOverlap = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left) > AlignmentTolerance;

        if (verticalOverlap && Math.Abs(b.Left - a.Right) <= AlignmentTolerance)
        {
            placed = new Point(anchorOrigin.X + anchorDip.Width, anchorOrigin.Y + (b.Top - a.Top) / anchorScale);
            return true;
        }

        if (verticalOverlap && Math.Abs(a.Left - b.Right) <= AlignmentTolerance)
        {
            placed = new Point(anchorOrigin.X - targetDip.Width, anchorOrigin.Y + (b.Top - a.Top) / anchorScale);
            return true;
        }

        if (horizontalOverlap && Math.Abs(b.Top - a.Bottom) <= AlignmentTolerance)
        {
            placed = new Point(anchorOrigin.X + (b.Left - a.Left) / anchorScale, anchorOrigin.Y + anchorDip.Height);
            return true;
        }

        if (horizontalOverlap && Math.Abs(a.Top - b.Bottom) <= AlignmentTolerance)
        {
            placed = new Point(anchorOrigin.X + (b.Left - a.Left) / anchorScale, anchorOrigin.Y - targetDip.Height);
            return true;
        }

        placed = default;
        return false;
    }

    private static Rect ToRect(NativeRect r)
    {
        return new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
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
