namespace Shell.Monitor.Helpers;

/// <summary>
/// Formats byte counts, transfer rates, and percentages consistently.
/// </summary>
public static class FormatHelper
{
    public static string FormatBytes(long bytes)
    {
        if (bytes < 0)
        {
            bytes = 0;
        }

        const double kb = 1024.0;
        const double mb = kb * 1024.0;
        const double gb = mb * 1024.0;

        return bytes switch
        {
            >= (long)gb => $"{bytes / gb:0.0} GB",
            >= (long)mb => $"{bytes / mb:0.0} MB",
            >= (long)kb => $"{bytes / kb:0} KB",
            _ => $"{bytes} B"
        };
    }

    public static string FormatRate(double bytesPerSec)
    {
        if (bytesPerSec < 0 || double.IsNaN(bytesPerSec) || double.IsInfinity(bytesPerSec))
        {
            bytesPerSec = 0;
        }

        const double kb = 1024.0;
        const double mb = kb * 1024.0;
        const double gb = mb * 1024.0;

        return bytesPerSec switch
        {
            >= gb => $"{bytesPerSec / gb:0.0} GB/s",
            >= mb => $"{bytesPerSec / mb:0.0} MB/s",
            >= kb => $"{bytesPerSec / kb:0} KB/s",
            _ => $"{bytesPerSec:0} B/s"
        };
    }

    public static string FormatPercent(double percent)
    {
        double clamped = double.IsNaN(percent) || double.IsInfinity(percent)
            ? 0
            : Math.Clamp(percent, 0, 100);
        return $"{clamped:0}%";
    }
}
