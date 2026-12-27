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
}
