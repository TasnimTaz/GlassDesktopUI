using System.Runtime.InteropServices;
using Shell.Core.Interfaces;

namespace Shell.Core.Services;

/// <summary>
/// Reads CPU usage via GetSystemTimes delta and RAM usage via GlobalMemoryStatusEx.
/// </summary>
public sealed class SystemMetricsService : ISystemMetricsService
{
    private CpuTimesSnapshot? _previousCpu;

    public static double ComputeCpuPercent(CpuTimesSnapshot previous, CpuTimesSnapshot current)
    {
        if (current.Kernel < previous.Kernel ||
            current.User < previous.User ||
            current.Idle < previous.Idle)
        {
            return 0;
        }

        ulong kernelDelta = current.Kernel - previous.Kernel;
        ulong userDelta = current.User - previous.User;
        ulong idleDelta = current.Idle - previous.Idle;

        // In Win32 GetSystemTimes, kernel time includes idle time.
        ulong total = kernelDelta + userDelta;
        if (total == 0)
        {
            return 0;
        }

        ulong busy = total > idleDelta ? total - idleDelta : 0;
        return Math.Clamp((double)busy / total * 100.0, 0, 100);
    }

    public SystemMetricsSnapshot Sample()
    {
        double cpuPercent = 0;
        if (TryReadCpuTimes(out CpuTimesSnapshot current))
        {
            if (_previousCpu is CpuTimesSnapshot previous)
            {
                cpuPercent = ComputeCpuPercent(previous, current);
            }

            _previousCpu = current;
        }

        (double usedGb, double totalGb, double ramPercent) = ReadMemoryStatus();
        return new SystemMetricsSnapshot(cpuPercent, usedGb, totalGb, ramPercent);
    }

    private static bool TryReadCpuTimes(out CpuTimesSnapshot snapshot)
    {
        if (GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user))
        {
            snapshot = new CpuTimesSnapshot(idle.ToUInt64(), kernel.ToUInt64(), user.ToUInt64());
            return true;
        }

        snapshot = default;
        return false;
    }

    private static (double UsedGb, double TotalGb, double Percent) ReadMemoryStatus()
    {
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref status) || status.TotalPhys == 0)
        {
            return (0, 0, 0);
        }

        const double bytesPerGb = 1024.0 * 1024.0 * 1024.0;
        double totalGb = status.TotalPhys / bytesPerGb;
        double usedBytes = status.TotalPhys - status.AvailPhys;
        double usedGb = usedBytes / bytesPerGb;
        double percent = Math.Clamp(usedBytes / status.TotalPhys * 100.0, 0, 100);
        return (usedGb, totalGb, percent);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint LowDateTime;
        public uint HighDateTime;

        public ulong ToUInt64() => ((ulong)HighDateTime << 32) | LowDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }
}
