using Shell.Monitor.Helpers;
using Xunit;

namespace Shell.Tests;

public sealed class ProcessCpuCalculatorTests
{
    [Fact]
    public void ComputeCpuPercent_ZeroElapsedOrZeroCores_ReturnsZero()
    {
        double zeroElapsed = ProcessCpuCalculator.ComputeCpuPercent(
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(2),
            TimeSpan.Zero,
            processorCount: 8);

        double zeroCores = ProcessCpuCalculator.ComputeCpuPercent(
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(1),
            processorCount: 0);

        Assert.Equal(0, zeroElapsed);
        Assert.Equal(0, zeroCores);
    }

    [Fact]
    public void ComputeCpuPercent_NegativeDelta_ReturnsZero()
    {
        double pct = ProcessCpuCalculator.ComputeCpuPercent(
            TimeSpan.FromSeconds(5),
            TimeSpan.FromSeconds(3),
            TimeSpan.FromSeconds(1),
            processorCount: 4);

        Assert.Equal(0, pct);
    }

    [Fact]
    public void ComputeCpuPercent_MultiCoreCalculation_ReturnsExpectedPercentage()
    {
        // 1.0s CPU time over 1.0s wall time on 4 cores = 25%.
        double pct = ProcessCpuCalculator.ComputeCpuPercent(
            TimeSpan.FromSeconds(10),
            TimeSpan.FromSeconds(11),
            TimeSpan.FromSeconds(1),
            processorCount: 4);

        Assert.Equal(25.0, pct, 3);
    }

    [Fact]
    public void ComputeCpuPercent_ExceedsHundred_ClampsToHundred()
    {
        double pct = ProcessCpuCalculator.ComputeCpuPercent(
            TimeSpan.Zero,
            TimeSpan.FromSeconds(10),
            TimeSpan.FromSeconds(1),
            processorCount: 4);

        Assert.Equal(100.0, pct);
    }
}
