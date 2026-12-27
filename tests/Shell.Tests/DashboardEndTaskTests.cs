using Shell.Monitor.Interfaces;
using Shell.Monitor.Models;
using Shell.Monitor.ViewModels;
using Xunit;

namespace Shell.Tests;

public sealed class DashboardEndTaskTests
{
    [Fact]
    public void EndSelectedTask_CapturesRowBeforeConfirmDialog()
    {
        var processService = new FakeProcessMonitorService();
        using var vm = new DashboardViewModel(new FakeMetricsService(), processService);

        var target = new ProcessRowViewModel(4242, "TargetApp", 1.5, "1.5%", 1024, "1 KB");
        vm.SelectedProcess = target;

        // Simulates a 1s sampling refresh clearing the selection while the confirmation dialog is open.
        vm.ConfirmEndTaskCallback = _ =>
        {
            vm.SelectedProcess = null;
            return true;
        };

        vm.EndSelectedTaskCommand.Execute(null);

        Assert.Equal(4242, processService.LastPid);
        Assert.Contains("TargetApp", vm.StatusMessage);
    }

    private sealed class FakeMetricsService : IDashboardMetricsService
    {
        public DashboardSnapshot SampleOnce() =>
            new(0, 0, 1, 0, 0, 0, 0, 0, 0, 0, "Fake", DateTimeOffset.UtcNow);

        public void Dispose() { }
    }

    private sealed class FakeProcessMonitorService : IProcessMonitorService
    {
        public int? LastPid { get; private set; }

        public IReadOnlyList<ProcessRow> SampleProcesses() => Array.Empty<ProcessRow>();

        public EndProcessResult TryEndProcess(int pid)
        {
            LastPid = pid;
            return new EndProcessResult(true, false, $"Ended process {pid}.");
        }
    }
}
