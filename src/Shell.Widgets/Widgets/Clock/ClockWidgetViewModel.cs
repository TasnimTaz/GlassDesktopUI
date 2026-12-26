using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Shell.Widgets.Interfaces;

namespace Shell.Widgets.Widgets.Clock;

/// <summary>
/// Clock widget ViewModel with 1-second timer (paused when hidden/unloaded) and 12/24h toggle.
/// </summary>
public sealed partial class ClockWidgetViewModel : ObservableObject, IWidget, IDisposable
{
    private readonly DispatcherTimer _timer;
    private ClockView? _view;
    private bool _disposed;

    [ObservableProperty] private string _timeText = string.Empty;
    [ObservableProperty] private string _meridiemText = string.Empty;
    [ObservableProperty] private string _dateText = string.Empty;
    [ObservableProperty] private bool _is24Hour;

    public ClockWidgetViewModel()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _timer.Tick += (_, _) => UpdateTime();
        UpdateTime();
    }

    public string Id => "clock";
    public string Title => "Clock";
    public TimeSpan? RefreshInterval => TimeSpan.FromSeconds(1);
    public string FormatLabel => Is24Hour ? "24H" : "12H";

    public FrameworkElement View
    {
        get
        {
            if (_view is null)
            {
                _view = new ClockView { DataContext = this };
                _view.Loaded += (_, _) => SetTimerRunning(true);
                _view.Unloaded += (_, _) => SetTimerRunning(false);
                _view.IsVisibleChanged += (_, e) => SetTimerRunning(e.NewValue is true && _view.IsLoaded);
            }

            return _view;
        }
    }

    public Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        UpdateTime();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void ToggleFormat()
    {
        Is24Hour = !Is24Hour;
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

    partial void OnIs24HourChanged(bool value)
    {
        OnPropertyChanged(nameof(FormatLabel));
        UpdateTime();
    }

    private void SetTimerRunning(bool run)
    {
        if (_disposed)
        {
            return;
        }

        if (run)
        {
            UpdateTime();
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }

    private void UpdateTime()
    {
        DateTime now = DateTime.Now;
        TimeText = Is24Hour ? now.ToString("HH:mm:ss") : now.ToString("hh:mm:ss");
        MeridiemText = Is24Hour ? string.Empty : now.ToString("tt");
        DateText = now.ToString("dddd, MMM d");
    }
}
