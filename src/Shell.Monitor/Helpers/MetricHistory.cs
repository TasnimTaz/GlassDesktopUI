using System.Windows;
using System.Windows.Media;

namespace Shell.Monitor.Helpers;

/// <summary>
/// Fixed-capacity ring buffer of metric samples that builds frozen WPF Path geometries.
/// </summary>
public sealed class MetricHistory
{
    public const int DefaultCapacity = 60;

    private readonly double[] _samples;
    private int _head;
    private int _count;

    public MetricHistory(int capacity = DefaultCapacity)
    {
        if (capacity < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be at least 2.");
        }

        _samples = new double[capacity];
    }

    public int Capacity => _samples.Length;
    public int Count => _count;

    public void Add(double value)
    {
        double clean = double.IsNaN(value) || double.IsInfinity(value) ? 0 : Math.Max(0, value);
        _samples[_head] = clean;
        _head = (_head + 1) % _samples.Length;
        if (_count < _samples.Length)
        {
            _count++;
        }
    }

    public IReadOnlyList<double> GetOrderedSamples()
    {
        var result = new double[_count];
        int start = (_head - _count + _samples.Length) % _samples.Length;
        for (int i = 0; i < _count; i++)
        {
            result[i] = _samples[(start + i) % _samples.Length];
        }

        return result;
    }

    public (Geometry LineGeometry, Geometry FillGeometry) BuildGeometries(
        double width,
        double height,
        double maxValue = 100)
    {
        if (width <= 0 || height <= 0 || maxValue <= 0)
        {
            return (Geometry.Empty, Geometry.Empty);
        }

        IReadOnlyList<double> values = GetOrderedSamples();
        if (values.Count == 0)
        {
            return (Geometry.Empty, Geometry.Empty);
        }

        int slots = _samples.Length;
        int offset = slots - values.Count;
        double stepX = width / Math.Max(1, slots - 1);

        var line = new StreamGeometry();
        using (StreamGeometryContext ctx = line.Open())
        {
            for (int i = 0; i < values.Count; i++)
            {
                double x = (offset + i) * stepX;
                double norm = Math.Clamp(values[i] / maxValue, 0, 1);
                double y = height - (norm * (height - 2)) - 1;
                var pt = new Point(x, y);
                if (i == 0)
                {
                    ctx.BeginFigure(pt, isFilled: false, isClosed: false);
                }
                else
                {
                    ctx.LineTo(pt, isStroked: true, isSmoothJoin: true);
                }
            }
        }
        line.Freeze();

        var fill = new StreamGeometry();
        using (StreamGeometryContext ctx = fill.Open())
        {
            double firstX = offset * stepX;
            ctx.BeginFigure(new Point(firstX, height), isFilled: true, isClosed: true);
            for (int i = 0; i < values.Count; i++)
            {
                double x = (offset + i) * stepX;
                double norm = Math.Clamp(values[i] / maxValue, 0, 1);
                double y = height - (norm * (height - 2)) - 1;
                ctx.LineTo(new Point(x, y), isStroked: false, isSmoothJoin: false);
            }

            double lastX = (offset + values.Count - 1) * stepX;
            ctx.LineTo(new Point(lastX, height), isStroked: false, isSmoothJoin: false);
        }
        fill.Freeze();

        return (line, fill);
    }
}
