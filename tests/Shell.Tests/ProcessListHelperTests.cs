using Shell.Monitor.Helpers;
using Shell.Monitor.Models;
using Xunit;

namespace Shell.Tests;

public sealed class ProcessListHelperTests
{
    private static readonly ProcessRow[] SampleRows =
    {
        new(100, "chrome", 12.5, 500_000_000),
        new(42, "explorer", 2.0, 120_000_000),
        new(777, "Code", 25.0, 900_000_000)
    };

    [Fact]
    public void FilterAndSort_SearchByNameOrPid_FiltersCaseInsensitively()
    {
        List<ProcessRow> byName = ProcessListHelper.FilterAndSort(
            SampleRows, "CODE", ProcessSortColumn.Name, descending: false);
        Assert.Single(byName);
        Assert.Equal(777, byName[0].Pid);

        List<ProcessRow> byPid = ProcessListHelper.FilterAndSort(
            SampleRows, "42", ProcessSortColumn.Pid, descending: false);
        Assert.Single(byPid);
        Assert.Equal("explorer", byPid[0].Name);
    }

    [Fact]
    public void FilterAndSort_SortsByCpuAndMemory()
    {
        List<ProcessRow> byCpuDesc = ProcessListHelper.FilterAndSort(
            SampleRows, null, ProcessSortColumn.Cpu, descending: true);
        Assert.Equal(new[] { 777, 100, 42 }, byCpuDesc.Select(r => r.Pid).ToArray());

        List<ProcessRow> byMemAsc = ProcessListHelper.FilterAndSort(
            SampleRows, null, ProcessSortColumn.Memory, descending: false);
        Assert.Equal(new[] { 42, 100, 777 }, byMemAsc.Select(r => r.Pid).ToArray());
    }
}
