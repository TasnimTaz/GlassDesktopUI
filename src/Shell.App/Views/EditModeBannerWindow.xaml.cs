using System.Windows;
using Shell.Widgets.Host;
using Shell.Widgets.Services;

namespace Shell.App.Views;

public partial class EditModeBannerWindow : Window
{
    public EditModeBannerWindow(WidgetManagerViewModel widgets)
    {
        DataContext = widgets;
        InitializeComponent();
        Loaded += (_, _) => PositionAtTopCenter();
        SizeChanged += (_, _) => PositionAtTopCenter();
    }

    private void PositionAtTopCenter()
    {
        IReadOnlyList<MonitorInfoModel> monitors = MonitorService.GetMonitors();
        MonitorInfoModel primary = MonitorService.ResolveMonitor(monitors, null);
        Rect work = primary.WorkAreaDip;

        Left = work.Left + Math.Max(0, (work.Width - ActualWidth) / 2.0);
        Top = work.Top + 12;
    }
}
