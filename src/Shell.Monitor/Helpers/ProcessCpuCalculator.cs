namespace Shell.Monitor.Helpers;

/// <summary>
/// Pure helper for computing per-process CPU% from TotalProcessorTime deltas.
/// </summary>
public static class ProcessCpuCalculator
{
    public static double ComputeCpuPercent(
        TimeSpan previousTotalProcessorTime,
        TimeSpan currentTotalProcessorTime,
        TimeSpan elapsed,
        int processorCount)
    {
        if (elapsed <= TimeSpan.Zero || processorCount <= 0)
        {
            return 0;
        }

        TimeSpan delta = currentTotalProcessorTime - previousTotalProcessorTime;
        if (delta <= TimeSpan.Zero)
        {
            return 0;
        }

        double totalAvailableMs = elapsed.TotalMilliseconds * processorCount;
        if (totalAvailableMs <= 0)
        {
            return 0;
        }

        return Math.Clamp(delta.TotalMilliseconds / totalAvailableMs * 100.0, 0, 100);
    }
}
