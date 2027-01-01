using System.Windows;
using Shell.Widgets.Services;
using Xunit;

namespace Shell.Tests;

public sealed class MonitorServiceMixedDpiTests
{
    [Fact]
    public void ConvertRawMonitors_Primary100Secondary150_NoOverlapOrGap()
    {
        var raw = new[]
        {
            new RawMonitorInfo("DISPLAY1", true,
                new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1040), 1.0),
            new RawMonitorInfo("DISPLAY2", false,
                new Rect(1920, 0, 1920, 1620), new Rect(1920, 0, 1920, 1560), 1.5)
        };

        IReadOnlyList<MonitorInfoModel> monitors = MonitorService.ConvertRawMonitors(raw);

        Assert.Equal(2, monitors.Count);
        Assert.Equal(new Rect(0, 0, 1920, 1080), monitors[0].BoundsDip);
        // Old code divided 1920 by 1.5 = 1280 DIP, overlapping the 100% monitor by 640 DIP.
        Assert.Equal(1920, monitors[1].BoundsDip.Left, 3);
        Assert.Equal(1280, monitors[1].BoundsDip.Width, 3);
        Assert.Equal(1080, monitors[1].BoundsDip.Height, 3);
        Assert.Equal(1920, monitors[1].WorkAreaDip.Left, 3);
        Assert.Equal(1040, monitors[1].WorkAreaDip.Height, 3);
    }

    [Fact]
    public void ConvertRawMonitors_Primary150Secondary100_NoGap()
    {
        var raw = new[]
        {
            new RawMonitorInfo("DISPLAY1", true,
                new Rect(0, 0, 2880, 1620), new Rect(0, 0, 2880, 1560), 1.5),
            new RawMonitorInfo("DISPLAY2", false,
                new Rect(2880, 0, 1920, 1080), new Rect(2880, 0, 1920, 1040), 1.0)
        };

        IReadOnlyList<MonitorInfoModel> monitors = MonitorService.ConvertRawMonitors(raw);

        Assert.Equal(new Rect(0, 0, 1920, 1080), monitors[0].BoundsDip);
        // Old code used 2880 / 1.0 = 2880 DIP, leaving a 960 DIP gap.
        Assert.Equal(1920, monitors[1].BoundsDip.Left, 3);
        Assert.Equal(1920, monitors[1].BoundsDip.Width, 3);
        Assert.Equal(1080, monitors[1].BoundsDip.Height, 3);
    }

    [Fact]
    public void ConvertRawMonitors_VerticalStackMixedScale_NoOverlapOrGap()
    {
        var raw = new[]
        {
            new RawMonitorInfo("DISPLAY1", true,
                new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1040), 1.0),
            new RawMonitorInfo("DISPLAY2", false,
                new Rect(0, 1080, 2880, 1620), new Rect(0, 1080, 2880, 1560), 1.5)
        };

        IReadOnlyList<MonitorInfoModel> monitors = MonitorService.ConvertRawMonitors(raw);

        Assert.Equal(1080, monitors[1].BoundsDip.Top, 3);
        Assert.Equal(0, monitors[1].BoundsDip.Left, 3);
        Assert.Equal(1920, monitors[1].BoundsDip.Width, 3);
        Assert.Equal(1080, monitors[1].BoundsDip.Height, 3);
    }

    [Fact]
    public void ResolveMonitorForRect_PartiallyOffScreen_UsesLargestWorkAreaOverlap()
    {
        var monitors = new[]
        {
            new MonitorInfoModel("DISPLAY1", true,
                new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1040), 1.0),
            new MonitorInfoModel("DISPLAY2", false,
                new Rect(1920, 0, 1920, 1080), new Rect(1920, 0, 1920, 1040), 1.5)
        };

        // Center is on DISPLAY1 (x=1900) but most of the widget is on DISPLAY2.
        MonitorInfoModel resolved = MonitorService.ResolveMonitorForRect(
            monitors, new Rect(1850, 100, 280, 160));

        Assert.Equal("DISPLAY2", resolved.DeviceName);

        (double cx, double cy, double cw, double ch) = MonitorService.ClampToWorkArea(
            1850 - resolved.WorkAreaDip.Left, 100 - resolved.WorkAreaDip.Top, 280, 160,
            resolved.WorkAreaDip);
        double absoluteX = resolved.WorkAreaDip.Left + cx;
        Assert.True(absoluteX >= resolved.WorkAreaDip.Left);
        Assert.True(absoluteX + cw <= resolved.WorkAreaDip.Right);
        Assert.Equal(280, cw);
        Assert.Equal(160, ch);
    }

    [Fact]
    public void ResolveMonitorForRect_EntirelyOffScreen_FallsBackToPrimary()
    {
        var monitors = new[]
        {
            new MonitorInfoModel("DISPLAY1", true,
                new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1040), 1.0)
        };

        MonitorInfoModel resolved = MonitorService.ResolveMonitorForRect(
            monitors, new Rect(-5000, -5000, 280, 160));

        Assert.Equal("DISPLAY1", resolved.DeviceName);
        (double cx, double cy, _, _) = MonitorService.ClampToWorkArea(
            -5000, -5000, 280, 160, resolved.WorkAreaDip);
        Assert.Equal(0, cx);
        Assert.Equal(0, cy);
    }
}
