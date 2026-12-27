using System.ComponentModel;
using System.Diagnostics;
using Shell.Monitor.Helpers;
using Shell.Monitor.Interfaces;
using Shell.Monitor.Models;

namespace Shell.Monitor.Services;

/// <summary>
/// Samples running processes with per-process CPU% deltas and supports ending tasks safely.
/// </summary>
public sealed class ProcessMonitorService : IProcessMonitorService
{
    private readonly Dictionary<int, (TimeSpan CpuTime, DateTimeOffset Timestamp)> _previous = new();
    private readonly int _processorCount = Math.Max(1, Environment.ProcessorCount);

    public IReadOnlyList<ProcessRow> SampleProcesses()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Process[] processes = Process.GetProcesses();
        var rows = new List<ProcessRow>(processes.Length);
        var seenPids = new HashSet<int>(processes.Length);

        foreach (Process proc in processes)
        {
            try
            {
                int pid = proc.Id;
                seenPids.Add(pid);

                long memoryBytes = proc.WorkingSet64;
                double cpuPercent = 0;

                try
                {
                    TimeSpan cpuTime = proc.TotalProcessorTime;
                    if (_previous.TryGetValue(pid, out (TimeSpan PrevCpu, DateTimeOffset PrevTime) prev))
                    {
                        cpuPercent = ProcessCpuCalculator.ComputeCpuPercent(
                            prev.PrevCpu,
                            cpuTime,
                            now - prev.PrevTime,
                            _processorCount);
                    }

                    _previous[pid] = (cpuTime, now);
                }
                catch (Win32Exception)
                {
                    // System/protected processes deny TotalProcessorTime access.
                }
                catch (InvalidOperationException)
                {
                    // Process exited mid-sample.
                }
                catch (NotSupportedException)
                {
                }

                rows.Add(new ProcessRow(pid, proc.ProcessName, cpuPercent, memoryBytes));
            }
            catch (InvalidOperationException)
            {
            }
            catch (Win32Exception)
            {
            }
            finally
            {
                proc.Dispose();
            }
        }

        List<int> stalePids = _previous.Keys.Where(pid => !seenPids.Contains(pid)).ToList();
        foreach (int stalePid in stalePids)
        {
            _previous.Remove(stalePid);
        }

        return rows;
    }

    public EndProcessResult TryEndProcess(int pid)
    {
        if (pid == Environment.ProcessId)
        {
            return new EndProcessResult(
                Success: false,
                AccessDenied: true,
                Message: "Cannot end Glass Desktop UI from its own dashboard.");
        }

        if (pid <= 4)
        {
            return new EndProcessResult(
                Success: false,
                AccessDenied: true,
                Message: "Access denied: cannot terminate critical system process.");
        }

        try
        {
            using Process proc = Process.GetProcessById(pid);
            string name = proc.ProcessName;
            proc.Kill(entireProcessTree: false);
            return new EndProcessResult(
                Success: true,
                AccessDenied: false,
                Message: $"Ended {name} (PID {pid}).");
        }
        catch (Win32Exception ex)
        {
            return new EndProcessResult(
                Success: false,
                AccessDenied: true,
                Message: $"Access denied ending PID {pid}: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            return new EndProcessResult(
                Success: false,
                AccessDenied: true,
                Message: $"Access denied ending PID {pid}: {ex.Message}");
        }
        catch (ArgumentException)
        {
            return new EndProcessResult(
                Success: false,
                AccessDenied: false,
                Message: $"Process (PID {pid}) has already exited.");
        }
        catch (InvalidOperationException)
        {
            return new EndProcessResult(
                Success: false,
                AccessDenied: false,
                Message: $"Process (PID {pid}) has already exited.");
        }
    }
}
