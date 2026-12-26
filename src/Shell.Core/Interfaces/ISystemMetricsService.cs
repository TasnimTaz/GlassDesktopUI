namespace Shell.Core.Interfaces;

public readonly record struct CpuTimesSnapshot(ulong Idle, ulong Kernel, ulong User);

public sealed record SystemMetricsSnapshot(
    double CpuPercent,
    double RamUsedGb,
    double RamTotalGb,
    double RamPercent);

/// <summary>
/// Samples system-wide CPU and memory usage for widgets and the system dashboard.
/// </summary>
public interface ISystemMetricsService
{
    SystemMetricsSnapshot Sample();
}
