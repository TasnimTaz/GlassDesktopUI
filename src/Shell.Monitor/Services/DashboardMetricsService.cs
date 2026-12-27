using System.Diagnostics;
using System.Net.NetworkInformation;
using Shell.Core.Interfaces;
using Shell.Core.Services;
using Shell.Monitor.Interfaces;
using Shell.Monitor.Models;

namespace Shell.Monitor.Services;

/// <summary>
/// Samples CPU, RAM, Disk, Network, and GPU metrics using a dedicated SystemMetricsService
/// instance so delta calculations stay independent of desktop widgets.
/// </summary>
public sealed class DashboardMetricsService : IDashboardMetricsService
{
    private readonly SystemMetricsService _cpuRam = new();
    private PerformanceCounter? _diskTimeCounter;
    private PerformanceCounter? _diskReadCounter;
    private PerformanceCounter? _diskWriteCounter;
    private readonly Dictionary<string, PerformanceCounter> _gpuCounters = new(StringComparer.OrdinalIgnoreCase);
    private DateTimeOffset _lastGpuRefresh = DateTimeOffset.MinValue;
    private long _prevNetSent;
    private long _prevNetReceived;
    private DateTimeOffset _prevNetTime = DateTimeOffset.MinValue;
    private bool _countersInitialized;
    private bool _disposed;

    public DashboardSnapshot SampleOnce()
    {
        if (_disposed)
        {
            return new DashboardSnapshot(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, "Disposed", DateTimeOffset.UtcNow);
        }

        EnsureCountersInitialized();

        DateTimeOffset now = DateTimeOffset.UtcNow;
        SystemMetricsSnapshot cpuRam = _cpuRam.Sample();
        (double diskPct, double diskRead, double diskWrite) = SampleDisk();
        (double netSent, double netRecv) = SampleNetwork(now);
        (double gpuPct, string gpuStatus) = SampleGpu(now);

        return new DashboardSnapshot(
            CpuPercent: cpuRam.CpuPercent,
            RamUsedGb: cpuRam.RamUsedGb,
            RamTotalGb: cpuRam.RamTotalGb,
            RamPercent: cpuRam.RamPercent,
            DiskPercent: diskPct,
            DiskReadBytesPerSec: diskRead,
            DiskWriteBytesPerSec: diskWrite,
            NetSentBytesPerSec: netSent,
            NetReceivedBytesPerSec: netRecv,
            GpuPercent: gpuPct,
            GpuStatus: gpuStatus,
            Timestamp: now);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _diskTimeCounter?.Dispose();
        _diskReadCounter?.Dispose();
        _diskWriteCounter?.Dispose();
        DisposeGpuCounters();
    }

    private void EnsureCountersInitialized()
    {
        if (_countersInitialized)
        {
            return;
        }

        _countersInitialized = true;

        try
        {
            _diskTimeCounter = new PerformanceCounter("LogicalDisk", "% Disk Time", "_Total", readOnly: true);
            _diskReadCounter = new PerformanceCounter("LogicalDisk", "Disk Read Bytes/sec", "_Total", readOnly: true);
            _diskWriteCounter = new PerformanceCounter("LogicalDisk", "Disk Write Bytes/sec", "_Total", readOnly: true);
            _ = _diskTimeCounter.NextValue();
            _ = _diskReadCounter.NextValue();
            _ = _diskWriteCounter.NextValue();
        }
        catch
        {
            _diskTimeCounter?.Dispose();
            _diskReadCounter?.Dispose();
            _diskWriteCounter?.Dispose();
            _diskTimeCounter = null;
            _diskReadCounter = null;
            _diskWriteCounter = null;
        }

        RefreshGpuCounters(DateTimeOffset.UtcNow);
    }

    private (double DiskPct, double ReadBps, double WriteBps) SampleDisk()
    {
        if (_diskTimeCounter is null || _diskReadCounter is null || _diskWriteCounter is null)
        {
            return (0, 0, 0);
        }

        try
        {
            double pct = Math.Clamp(_diskTimeCounter.NextValue(), 0, 100);
            double read = Math.Max(0, _diskReadCounter.NextValue());
            double write = Math.Max(0, _diskWriteCounter.NextValue());
            return (pct, read, write);
        }
        catch
        {
            return (0, 0, 0);
        }
    }

    private (double SentBps, double RecvBps) SampleNetwork(DateTimeOffset now)
    {
        long totalSent = 0;
        long totalRecv = 0;

        try
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                IPInterfaceStatistics stats = nic.GetIPStatistics();
                totalSent += stats.BytesSent;
                totalRecv += stats.BytesReceived;
            }
        }
        catch
        {
            return (0, 0);
        }

        if (_prevNetTime == DateTimeOffset.MinValue)
        {
            _prevNetSent = totalSent;
            _prevNetReceived = totalRecv;
            _prevNetTime = now;
            return (0, 0);
        }

        double elapsed = (now - _prevNetTime).TotalSeconds;
        double sentBps = elapsed > 0 && totalSent >= _prevNetSent ? (totalSent - _prevNetSent) / elapsed : 0;
        double recvBps = elapsed > 0 && totalRecv >= _prevNetReceived ? (totalRecv - _prevNetReceived) / elapsed : 0;

        _prevNetSent = totalSent;
        _prevNetReceived = totalRecv;
        _prevNetTime = now;
        return (sentBps, recvBps);
    }

    private (double GpuPct, string Status) SampleGpu(DateTimeOffset now)
    {
        if ((now - _lastGpuRefresh).TotalSeconds >= 10)
        {
            RefreshGpuCounters(now);
        }

        if (_gpuCounters.Count == 0)
        {
            return (0, "Unavailable (no 3D engine counter)");
        }

        double sum = 0;
        bool needsRefresh = false;

        foreach (PerformanceCounter counter in _gpuCounters.Values)
        {
            try
            {
                sum += counter.NextValue();
            }
            catch (InvalidOperationException)
            {
                needsRefresh = true;
            }
            catch
            {
                // Ignore transient counter read issues.
            }
        }

        if (needsRefresh)
        {
            RefreshGpuCounters(now);
        }

        return (Math.Clamp(sum, 0, 100), "GPU Engine (3D)");
    }

    private void RefreshGpuCounters(DateTimeOffset now)
    {
        _lastGpuRefresh = now;

        try
        {
            if (!PerformanceCounterCategory.Exists("GPU Engine"))
            {
                DisposeGpuCounters();
                return;
            }

            var category = new PerformanceCounterCategory("GPU Engine");
            var live = category.GetInstanceNames()
                .Where(n => n.EndsWith("engtype_3D", StringComparison.OrdinalIgnoreCase))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (string dead in _gpuCounters.Keys.Where(k => !live.Contains(k)).ToList())
            {
                _gpuCounters[dead].Dispose();
                _gpuCounters.Remove(dead);
            }

            foreach (string name in live.Where(n => !_gpuCounters.ContainsKey(n)))
            {
                var counter = new PerformanceCounter("GPU Engine", "Utilization Percentage", name, readOnly: true);
                _ = counter.NextValue();
                _gpuCounters[name] = counter;
            }
        }
        catch
        {
            DisposeGpuCounters();
        }
    }

    private void DisposeGpuCounters()
    {
        foreach (PerformanceCounter counter in _gpuCounters.Values)
        {
            counter.Dispose();
        }

        _gpuCounters.Clear();
    }
}
