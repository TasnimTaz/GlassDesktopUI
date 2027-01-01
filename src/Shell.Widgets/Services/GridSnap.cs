namespace Shell.Widgets.Services;

/// <summary>
/// Snaps widget coordinates and dimensions to the configured grid size.
/// </summary>
public static class GridSnap
{
    public static double Snap(double value, double gridSize)
    {
        if (gridSize <= 0 || double.IsNaN(value) || double.IsInfinity(value))
        {
            return value;
        }

        return Math.Round(value / gridSize, MidpointRounding.AwayFromZero) * gridSize;
    }

    public static (double X, double Y, double W, double H) SnapRect(
        double x,
        double y,
        double w,
        double h,
        double gridSize,
        double minWidth = 260,
        double minHeight = 160)
    {
        double snappedX = Snap(x, gridSize);
        double snappedY = Snap(y, gridSize);
        double snappedW = Math.Max(minWidth, Snap(w, gridSize));
        double snappedH = Math.Max(minHeight, Snap(h, gridSize));
        return (snappedX, snappedY, snappedW, snappedH);
    }
}
