namespace Shell.Monitor.Models;

/// <summary>
/// Snapshot of a single running process for the virtualized process list.
/// </summary>
public sealed record ProcessRow(
    int Pid,
    string Name,
    double CpuPercent,
    long MemoryBytes);
