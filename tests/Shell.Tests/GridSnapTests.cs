using Shell.Widgets.Services;
using Xunit;

namespace Shell.Tests;

public sealed class GridSnapTests
{
    [Theory]
    [InlineData(10, 8, 8)]
    [InlineData(12, 8, 16)]
    [InlineData(23, 8, 24)]
    [InlineData(24, 16, 32)]
    [InlineData(7, 16, 0)]
    public void Snap_RoundsToNearestGridStep(double value, double gridSize, double expected)
    {
        Assert.Equal(expected, GridSnap.Snap(value, gridSize));
    }

    [Fact]
    public void SnapRect_EnforcesMinimumDimensions()
    {
        (double x, double y, double w, double h) = GridSnap.SnapRect(
            13, 19, 80, 50, gridSize: 8, minWidth: 180, minHeight: 110);

        Assert.Equal(16, x);
        Assert.Equal(16, y);
        Assert.Equal(180, w);
        Assert.Equal(110, h);
    }
}
