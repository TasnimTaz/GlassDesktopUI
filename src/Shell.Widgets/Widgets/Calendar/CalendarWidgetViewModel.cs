using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Shell.Widgets.Interfaces;

namespace Shell.Widgets.Widgets.Calendar;

public sealed record CalendarDayCell(
    int Day,
    bool IsCurrentMonth,
    bool IsToday);

/// <summary>
/// Monthly calendar widget with today highlight and month navigation.
/// </summary>
public sealed partial class CalendarWidgetViewModel : ObservableObject, IWidget
{
    private DateTime _displayMonth;
    private CalendarView? _view;

    [ObservableProperty] private string _monthTitle = string.Empty;
    [ObservableProperty] private ObservableCollection<CalendarDayCell> _days = new();

    public CalendarWidgetViewModel()
    {
        _displayMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        RebuildGrid();
    }

    public string Id => "calendar";
    public string Title => "Calendar";
    public TimeSpan? RefreshInterval => TimeSpan.FromMinutes(1);

    public FrameworkElement View => _view ??= new CalendarView { DataContext = this };

    public Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        RebuildGrid();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void PreviousMonth()
    {
        _displayMonth = _displayMonth.AddMonths(-1);
        RebuildGrid();
    }

    [RelayCommand]
    private void NextMonth()
    {
        _displayMonth = _displayMonth.AddMonths(1);
        RebuildGrid();
    }

    [RelayCommand]
    private void GoToToday()
    {
        _displayMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        RebuildGrid();
    }

    private void RebuildGrid()
    {
        MonthTitle = _displayMonth.ToString("MMMM yyyy");
        DateTime today = DateTime.Today;
        int startOffset = (int)_displayMonth.DayOfWeek;
        DateTime gridStart = _displayMonth.AddDays(-startOffset);

        var cells = new List<CalendarDayCell>(42);
        for (int i = 0; i < 42; i++)
        {
            DateTime date = gridStart.AddDays(i);
            cells.Add(new CalendarDayCell(
                date.Day,
                date.Month == _displayMonth.Month && date.Year == _displayMonth.Year,
                date.Date == today));
        }

        Days = new ObservableCollection<CalendarDayCell>(cells);
    }
}
