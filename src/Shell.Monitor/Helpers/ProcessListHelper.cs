using Shell.Monitor.Models;

namespace Shell.Monitor.Helpers;

public enum ProcessSortColumn
{
    Name,
    Pid,
    Cpu,
    Memory
}

/// <summary>
/// Pure search and sort helper for the process list.
/// </summary>
public static class ProcessListHelper
{
    public static List<ProcessRow> FilterAndSort(
        IEnumerable<ProcessRow> rows,
        string? searchQuery,
        ProcessSortColumn sortColumn,
        bool descending)
    {
        ArgumentNullException.ThrowIfNull(rows);

        IEnumerable<ProcessRow> filtered = rows;
        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            string q = searchQuery.Trim();
            filtered = filtered.Where(r =>
                r.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Pid.ToString().Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        IOrderedEnumerable<ProcessRow> ordered = sortColumn switch
        {
            ProcessSortColumn.Name => descending
                ? filtered.OrderByDescending(r => r.Name, StringComparer.OrdinalIgnoreCase)
                : filtered.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase),
            ProcessSortColumn.Pid => descending
                ? filtered.OrderByDescending(r => r.Pid)
                : filtered.OrderBy(r => r.Pid),
            ProcessSortColumn.Memory => descending
                ? filtered.OrderByDescending(r => r.MemoryBytes)
                : filtered.OrderBy(r => r.MemoryBytes),
            ProcessSortColumn.Cpu or _ => descending
                ? filtered.OrderByDescending(r => r.CpuPercent)
                : filtered.OrderBy(r => r.CpuPercent)
        };

        return ordered.ThenBy(r => r.Pid).ToList();
    }
}
