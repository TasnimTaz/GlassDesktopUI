using Shell.Monitor.Models;

namespace Shell.Monitor.Interfaces;

public interface IDashboardMetricsService : IDisposable
{
    DashboardSnapshot SampleOnce();
}

public sealed record EndProcessResult(bool Success, bool AccessDenied, string Message);

public interface IProcessMonitorService
{
    IReadOnlyList<ProcessRow> SampleProcesses();
    EndProcessResult TryEndProcess(int pid);
}
