using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Shell.Core.Interfaces;
using Shell.Widgets.Interfaces;

namespace Shell.Widgets.Widgets.CpuRam;

/// <summary>
/// Displays live CPU and RAM usage sampled once per second.
/// </summary>
public sealed partial class CpuRamWidgetViewModel : ObservableObject, IWidget, IDisposable
{
    private readonly ISystemMetricsService _metrics;
    private readonly DispatcherTimer _timer;
    private CpuRamView? _view;
    private bool _disposed;

    [ObservableProperty] private double _cpuPercent;
    [ObservableProperty] private double _ramPercent;
    [ObservableProperty] private string _cpuLabel = "0%";
    [ObservableProperty] private string _ramLabel = "0.0 / 0.0 GB";

    public CpuRamWidgetViewModel(ISystemMetricsService metrics)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        _metrics = metrics;

        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _timer.Tick += (_, _) => SampleNow();
        SampleNow();
    }

    public string Id => "cpu-ram";
    public string Title => "CPU / RAM";
    public TimeSpan? RefreshInterval => TimeSpan.FromSeconds(1);

    public FrameworkElement View
    {
        get
        {
            if (_view is null)
            {
                _view = new CpuRamView { DataContext = this };
                _view.Loaded += (_, _) => SetTimerRunning(true);
                _view.Unloaded += (_, _) => SetTimerRunning(false);
                _view.IsVisibleChanged += (_, e) => SetTimerRunning(e.NewValue is true && _view.IsLoaded);
            }

            return _view;
        }
    }

    public Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        SampleNow();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Stop();
    }

    private void SetTimerRunning(bool run)
    {
        if (_disposed)
        {
            return;
        }

        if (run)
        {
            SampleNow();
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }

    private void SampleNow()
    {
        SystemMetricsSnapshot snapshot = _metrics.Sample();
        CpuPercent = snapshot.CpuPercent;
        RamPercent = snapshot.RamPercent;
        CpuLabel = $"{snapshot.CpuPercent:0}%";
        RamLabel = $"{snapshot.RamUsedGb:0.0} / {snapshot.RamTotalGb:0.0} GB";
    }
}
