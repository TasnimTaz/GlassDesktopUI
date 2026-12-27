namespace Shell.Monitor.Models;

/// <summary>
/// Point-in-time system performance metrics sampled once per second.
/// </summary>
public sealed record DashboardSnapshot(
    double CpuPercent,
    double RamUsedGb,
    double RamTotalGb,
    double RamPercent,
    double DiskPercent,
    double DiskReadBytesPerSec,
    double DiskWriteBytesPerSec,
    double NetSentBytesPerSec,
    double NetReceivedBytesPerSec,
    double GpuPercent,
    string GpuStatus,
    DateTimeOffset Timestamp);
