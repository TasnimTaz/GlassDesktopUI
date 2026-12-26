using Shell.Widgets.Services;
using Xunit;

namespace Shell.Tests;

public sealed class WallpaperCropMapperTests
{
    private static readonly Rect MonitorBounds = new(0, 0, 1920, 1080);
    private static readonly Rect VirtualBounds = new(0, 0, 3840, 1080);
    private static readonly Size ImageSize = new(1920, 1080);

    [Theory]
    [InlineData("10", "0", WallpaperFitStyle.Fill)]
    [InlineData("6", "0", WallpaperFitStyle.Fit)]
    [InlineData("2", "0", WallpaperFitStyle.Stretch)]
    [InlineData("0", "0", WallpaperFitStyle.Center)]
    [InlineData("0", "1", WallpaperFitStyle.Tile)]
    [InlineData("22", "0", WallpaperFitStyle.Span)]
    public void ParseStyle_MapsRegistryValues(string style, string tile, WallpaperFitStyle expected)
    {
        Assert.Equal(expected, WallpaperCropMapper.ParseStyle(style, tile));
    }

    [Theory]
    [InlineData(WallpaperFitStyle.Fill)]
    [InlineData(WallpaperFitStyle.Fit)]
    [InlineData(WallpaperFitStyle.Stretch)]
    [InlineData(WallpaperFitStyle.Center)]
    public void Map_StandardStyles_ReturnsExpectedQuarterViewbox(WallpaperFitStyle style)
    {
        var widget = new Rect(960, 540, 480, 270);
        WallpaperCropResult result = WallpaperCropMapper.Map(
            widget, MonitorBounds, VirtualBounds, ImageSize, style);

        Assert.False(result.IsTiled);
        Assert.Equal(0.5, result.NormalizedViewbox.X, 3);
        Assert.Equal(0.5, result.NormalizedViewbox.Y, 3);
        Assert.Equal(0.25, result.NormalizedViewbox.Width, 3);
        Assert.Equal(0.25, result.NormalizedViewbox.Height, 3);
    }

    [Fact]
    public void Map_TileStyle_ReturnsTileOffsets()
    {
        var widget = new Rect(100, 50, 260, 160);
        WallpaperCropResult result = WallpaperCropMapper.Map(
            widget, MonitorBounds, VirtualBounds, new Size(512, 512), WallpaperFitStyle.Tile);

        Assert.True(result.IsTiled);
        Assert.Equal(512, result.TileWidth);
        Assert.Equal(-100, result.TileOffsetX);
        Assert.Equal(-50, result.TileOffsetY);
    }

    [Fact]
    public void Map_SpanStyle_MapsAcrossVirtualScreen()
    {
        // 1920x1080 image spanned across 3840x1080 => cover scale 2x => 3840x2160 centered vertically (-540..+1620).
        var widgetOnRightMonitor = new Rect(1920, 0, 1920, 1080);
        WallpaperCropResult result = WallpaperCropMapper.Map(
            widgetOnRightMonitor, MonitorBounds, VirtualBounds, ImageSize, WallpaperFitStyle.Span);

        Assert.False(result.IsTiled);
        Assert.Equal(0.5, result.NormalizedViewbox.X, 3);
        Assert.Equal(0.25, result.NormalizedViewbox.Y, 3);
        Assert.Equal(0.5, result.NormalizedViewbox.Width, 3);
        Assert.Equal(0.5, result.NormalizedViewbox.Height, 3);
    }
}
