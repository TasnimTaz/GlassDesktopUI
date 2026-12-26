using Shell.Core.Interfaces;
using Shell.Core.Services;
using Xunit;

namespace Shell.Tests;

public sealed class CpuDeltaTests
{
    [Fact]
    public void ComputeCpuPercent_AllIdle_ReturnsZero()
    {
        var prev = new CpuTimesSnapshot(1000, 1500, 500);
        var curr = new CpuTimesSnapshot(2000, 2500, 500);

        Assert.Equal(0, SystemMetricsService.ComputeCpuPercent(prev, curr), 3);
    }

    [Fact]
    public void ComputeCpuPercent_HalfBusy_ReturnsFifty()
    {
        var prev = new CpuTimesSnapshot(1000, 2000, 1000);
        // Total delta = (2500 - 2000) + (1500 - 1000) = 1000; idle delta = 500 => 50% busy.
        var curr = new CpuTimesSnapshot(1500, 2500, 1500);

        Assert.Equal(50.0, SystemMetricsService.ComputeCpuPercent(prev, curr), 3);
    }

    [Fact]
    public void ComputeCpuPercent_ZeroTotalDelta_ReturnsZero()
    {
        var snap = new CpuTimesSnapshot(100, 200, 300);
        Assert.Equal(0, SystemMetricsService.ComputeCpuPercent(snap, snap));
    }

    [Fact]
    public void ComputeCpuPercent_CounterRegression_ReturnsZero()
    {
        var prev = new CpuTimesSnapshot(2000, 3000, 1000);
        var curr = new CpuTimesSnapshot(1000, 2000, 500);

        Assert.Equal(0, SystemMetricsService.ComputeCpuPercent(prev, curr));
    }
}
