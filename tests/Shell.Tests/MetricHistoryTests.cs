using System.Windows.Media;
using Shell.Monitor.Helpers;
using Xunit;

namespace Shell.Tests;

public sealed class MetricHistoryTests
{
    [Fact]
    public void Add_BeyondCapacity_WrapsAroundAndPreservesLatest()
    {
        var history = new MetricHistory(capacity: 5);
        for (int i = 1; i <= 8; i++)
        {
            history.Add(i * 10);
        }

        IReadOnlyList<double> samples = history.GetOrderedSamples();
        Assert.Equal(new double[] { 40, 50, 60, 70, 80 }, samples);
    }

    [Fact]
    public void Add_SanitizesNaNAndNegativeValues()
    {
        var history = new MetricHistory(capacity: 4);
        history.Add(-15);
        history.Add(double.NaN);
        history.Add(double.PositiveInfinity);
        history.Add(42);

        Assert.Equal(new double[] { 0, 0, 0, 42 }, history.GetOrderedSamples());
    }

    [Fact]
    public void BuildGeometries_ReturnsFrozenGeometriesWithinBounds()
    {
        var history = new MetricHistory(capacity: 10);
        history.Add(10);
        history.Add(50);
        history.Add(90);

        (Geometry line, Geometry fill) = history.BuildGeometries(width: 260, height: 64, maxValue: 100);

        Assert.True(line.IsFrozen);
        Assert.True(fill.IsFrozen);
        Assert.False(line.IsEmpty());
        Assert.False(fill.IsEmpty());
        Assert.True(line.Bounds.Width <= 260.1);
        Assert.True(fill.Bounds.Height <= 64.1);
    }
}
