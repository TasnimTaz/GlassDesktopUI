using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Shell.Monitor.Helpers;
using Shell.Monitor.Interfaces;
using Shell.Monitor.Models;

namespace Shell.Monitor.ViewModels;

public sealed record ProcessRowViewModel(
    int Pid,
    string Name,
    double CpuPercent,
    string CpuText,
    long MemoryBytes,
    string MemoryText);

/// <summary>
/// ViewModel for the System Dashboard: 1s background sampling, 60-sample graph geometries,
/// searchable/sortable process list, and confirmed End Task.
/// </summary>
public sealed partial class DashboardViewModel : ObservableObject, IDisposable
{
    public const double GraphWidth = 260;
    public const double GraphHeight = 64;

    private readonly IDashboardMetricsService _metricsService;
    private readonly IProcessMonitorService _processService;

    private readonly MetricHistory _cpuHistory = new();
    private readonly MetricHistory _ramHistory = new();
    private readonly MetricHistory _diskHistory = new();
    private readonly MetricHistory _netHistory = new();
    private readonly MetricHistory _gpuHistory = new();

    private readonly object _stateGate = new();
    private IReadOnlyList<ProcessRow> _latestProcesses = Array.Empty<ProcessRow>();
    private CancellationTokenSource? _samplingCts;
    private Task? _samplingTask;
    private bool _disposed;

    [ObservableProperty] private MetricSeries _cpuSeries = CreateEmptySeries("0%", "—");
    [ObservableProperty] private MetricSeries _ramSeries = CreateEmptySeries("0%", "—");
    [ObservableProperty] private MetricSeries _diskSeries = CreateEmptySeries("0%", "R: 0 B/s · W: 0 B/s");
    [ObservableProperty] private MetricSeries _netSeries = CreateEmptySeries("0 B/s", "↑ 0 B/s · ↓ 0 B/s");
    [ObservableProperty] private MetricSeries _gpuSeries = CreateEmptySeries("0%", "Initializing...");

    [ObservableProperty] private ObservableCollection<ProcessRowViewModel> _processes = new();
    [ObservableProperty] private ProcessRowViewModel? _selectedProcess;
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private ProcessSortColumn _sortColumn = ProcessSortColumn.Cpu;
    [ObservableProperty] private bool _sortDescending = true;
    [ObservableProperty] private string _statusMessage = "Ready";
    [ObservableProperty] private string _processCountText = "0 processes";

    public DashboardViewModel(
        IDashboardMetricsService metricsService,
        IProcessMonitorService processService)
    {
        ArgumentNullException.ThrowIfNull(metricsService);
        ArgumentNullException.ThrowIfNull(processService);
        _metricsService = metricsService;
        _processService = processService;
    }

    public Func<ProcessRowViewModel, bool>? ConfirmEndTaskCallback { get; set; }

    public bool IsProcessListEmpty => Processes.Count == 0;

    public void StartSampling()
    {
        if (_disposed)
        {
            return;
        }

        lock (_stateGate)
        {
            if (_samplingCts is not null)
            {
                return;
            }

            _samplingCts = new CancellationTokenSource();
            CancellationToken token = _samplingCts.Token;
            _samplingTask = Task.Run(() => SampleLoopAsync(token), token);
        }
    }

    public void StopSampling()
    {
        CancellationTokenSource? cts;
        lock (_stateGate)
        {
            cts = _samplingCts;
            _samplingCts = null;
        }

        if (cts is not null)
        {
            cts.Cancel();
            cts.Dispose();
        }
    }

    [RelayCommand]
    private void SortBy(string? columnName)
    {
        if (!Enum.TryParse(columnName, ignoreCase: true, out ProcessSortColumn column))
        {
            return;
        }

        if (SortColumn == column)
        {
            SortDescending = !SortDescending;
        }
        else
        {
            SortColumn = column;
            SortDescending = column is ProcessSortColumn.Cpu or ProcessSortColumn.Memory;
        }

        ApplyProcessFilterAndSort();
    }

    [RelayCommand]
    private void EndSelectedTask()
    {
        ProcessRowViewModel? target = SelectedProcess;
        if (target is null)
        {
            StatusMessage = "Select a process first.";
            return;
        }

        // Capture the row before showing the modal dialog: live sampling may clear SelectedProcess meanwhile.
        bool confirmed = ConfirmEndTaskCallback?.Invoke(target) ?? false;
        if (!confirmed)
        {
            StatusMessage = $"Cancelled ending {target.Name} (PID {target.Pid}).";
            return;
        }

        EndProcessResult result = _processService.TryEndProcess(target.Pid);
        StatusMessage = $"{target.Name} (PID {target.Pid}): {result.Message}";
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopSampling();
        _metricsService.Dispose();
    }

    partial void OnSearchQueryChanged(string value)
    {
        ApplyProcessFilterAndSort();
    }

    private async Task SampleLoopAsync(CancellationToken token)
    {
        SampleAndPublish(token);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                SampleAndPublish(token);
            }
        }
        catch (OperationCanceledException)
        {
            // Sampling stopped (minimized or closed).
        }
    }

    private void SampleAndPublish(CancellationToken token)
    {
        if (token.IsCancellationRequested || _disposed)
        {
            return;
        }

        DashboardSnapshot snap = _metricsService.SampleOnce();
        IReadOnlyList<ProcessRow> rows = _processService.SampleProcesses();

        _cpuHistory.Add(snap.CpuPercent);
        _ramHistory.Add(snap.RamPercent);
        _diskHistory.Add(snap.DiskPercent);
        _netHistory.Add(snap.NetSentBytesPerSec + snap.NetReceivedBytesPerSec);
        _gpuHistory.Add(snap.GpuPercent);

        (Geometry cpuLine, Geometry cpuFill) = _cpuHistory.BuildGeometries(GraphWidth, GraphHeight, 100);
        (Geometry ramLine, Geometry ramFill) = _ramHistory.BuildGeometries(GraphWidth, GraphHeight, 100);
        (Geometry diskLine, Geometry diskFill) = _diskHistory.BuildGeometries(GraphWidth, GraphHeight, 100);

        double netMax = Math.Max(1024 * 100, _netHistory.GetOrderedSamples().DefaultIfEmpty(0).Max() * 1.15);
        (Geometry netLine, Geometry netFill) = _netHistory.BuildGeometries(GraphWidth, GraphHeight, netMax);
        (Geometry gpuLine, Geometry gpuFill) = _gpuHistory.BuildGeometries(GraphWidth, GraphHeight, 100);

        var cpuSeries = new MetricSeries(
            cpuLine, cpuFill,
            FormatHelper.FormatPercent(snap.CpuPercent),
            $"{Environment.ProcessorCount} logical cores");
        var ramSeries = new MetricSeries(
            ramLine, ramFill,
            FormatHelper.FormatPercent(snap.RamPercent),
            $"{snap.RamUsedGb:0.0} / {snap.RamTotalGb:0.0} GB");
        var diskSeries = new MetricSeries(
            diskLine, diskFill,
            FormatHelper.FormatPercent(snap.DiskPercent),
            $"R: {FormatHelper.FormatRate(snap.DiskReadBytesPerSec)} · W: {FormatHelper.FormatRate(snap.DiskWriteBytesPerSec)}");
        var netSeries = new MetricSeries(
            netLine, netFill,
            FormatHelper.FormatRate(snap.NetSentBytesPerSec + snap.NetReceivedBytesPerSec),
            $"↑ {FormatHelper.FormatRate(snap.NetSentBytesPerSec)} · ↓ {FormatHelper.FormatRate(snap.NetReceivedBytesPerSec)}");
        var gpuSeries = new MetricSeries(
            gpuLine, gpuFill,
            FormatHelper.FormatPercent(snap.GpuPercent),
            snap.GpuStatus);

        if (token.IsCancellationRequested || _disposed)
        {
            return;
        }

        _latestProcesses = rows;
        List<ProcessRowViewModel> viewRows = BuildProcessViewRows(rows);

        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (token.IsCancellationRequested || _disposed)
            {
                return;
            }

            CpuSeries = cpuSeries;
            RamSeries = ramSeries;
            DiskSeries = diskSeries;
            NetSeries = netSeries;
            GpuSeries = gpuSeries;

            int? selectedPid = SelectedProcess?.Pid;
            Processes = new ObservableCollection<ProcessRowViewModel>(viewRows);
            ProcessCountText = $"{viewRows.Count} processes";
            OnPropertyChanged(nameof(IsProcessListEmpty));
            if (selectedPid is int pid)
            {
                SelectedProcess = Processes.FirstOrDefault(p => p.Pid == pid);
            }
        });
    }

    private void ApplyProcessFilterAndSort()
    {
        List<ProcessRowViewModel> viewRows = BuildProcessViewRows(_latestProcesses);
        int? selectedPid = SelectedProcess?.Pid;
        Processes = new ObservableCollection<ProcessRowViewModel>(viewRows);
        ProcessCountText = $"{viewRows.Count} processes";
        if (selectedPid is int pid)
        {
            SelectedProcess = Processes.FirstOrDefault(p => p.Pid == pid);
        }
    }

    private List<ProcessRowViewModel> BuildProcessViewRows(IReadOnlyList<ProcessRow> source)
    {
        List<ProcessRow> sorted = ProcessListHelper.FilterAndSort(source, SearchQuery, SortColumn, SortDescending);
        return sorted.Select(r => new ProcessRowViewModel(
            r.Pid,
            r.Name,
            r.CpuPercent,
            $"{r.CpuPercent:0.0}%",
            r.MemoryBytes,
            FormatHelper.FormatBytes(r.MemoryBytes))).ToList();
    }

    private static MetricSeries CreateEmptySeries(string valueText, string subText) =>
        new(Geometry.Empty, Geometry.Empty, valueText, subText);
}
