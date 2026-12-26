using Shell.Widgets.Models;
using Shell.Widgets.Services;
using Shell.Widgets.Stores;
using Xunit;

namespace Shell.Tests;

public sealed class WidgetLayoutStoreTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(),
        "GlassDesktopUI_WidgetTests_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void SaveAndLoad_RoundTripsLayoutsAndSettings()
    {
        string path = Path.Combine(_tempDir, "widgets.json");
        var store = new JsonWidgetLayoutStore(path);

        var settings = new WidgetSettings
        {
            Locked = true,
            EditMode = false,
            GridSize = 16,
            Enabled = new Dictionary<string, bool> { ["clock"] = true, ["notes"] = false },
            Layouts = new List<WidgetLayout>
            {
                new("clock", 120, 40, 260, 125, @"\\.\DISPLAY1"),
                new("notes", 120, 180, 260, 160, @"\\.\DISPLAY2")
            }
        };

        store.Save(settings);
        WidgetSettings loaded = store.Load();

        Assert.True(loaded.Locked);
        Assert.Equal(16, loaded.GridSize);
        Assert.False(loaded.Enabled["notes"]);
        Assert.Equal(2, loaded.Layouts.Count);
        Assert.Equal(@"\\.\DISPLAY2", loaded.Layouts[1].Monitor);
    }

    [Fact]
    public void Load_CorruptJson_ReturnsDefaults()
    {
        Directory.CreateDirectory(_tempDir);
        string path = Path.Combine(_tempDir, "widgets.json");
        File.WriteAllText(path, "{ broken json !!!");

        var store = new JsonWidgetLayoutStore(path);
        WidgetSettings loaded = store.Load();

        Assert.False(loaded.Locked);
        Assert.Equal(WidgetSettings.DefaultGridSize, loaded.GridSize);
        Assert.True(loaded.Enabled["clock"]);
    }

    [Fact]
    public void ResolveMonitorAndClamp_MissingMonitorFallsBackToPrimaryAndClamps()
    {
        var monitors = new List<MonitorInfoModel>
        {
            new(@"\\.\DISPLAY1", true, new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1040), 1.0)
        };

        MonitorInfoModel resolved = MonitorService.ResolveMonitor(monitors, @"\\.\DISPLAY99");
        Assert.Equal(@"\\.\DISPLAY1", resolved.DeviceName);

        (double x, double y, double w, double h) = MonitorService.ClampToWorkArea(
            2500, 1500, 260, 160, resolved.WorkAreaDip);

        Assert.Equal(1920 - 260, x);
        Assert.Equal(1040 - 160, y);
        Assert.Equal(260, w);
        Assert.Equal(160, h);
    }
}
