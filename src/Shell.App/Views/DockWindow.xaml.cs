using System.Windows;
using Shell.App.ViewModels;
using Shell.Widgets.Services;
using Shell.Widgets.Widgets.AppLauncher;

namespace Shell.App.Views;

public partial class DockWindow : Window
{
    private readonly DemoViewModel _viewModel;
    private readonly Action _onOpenHome;
    private readonly Action _toggleWidgets;
    private readonly Action _exit;

    public DockWindow(DemoViewModel viewModel, Action onOpenHome, Action toggleWidgets, Action exit)
    {
        _viewModel = viewModel;
        _onOpenHome = onOpenHome;
        _toggleWidgets = toggleWidgets;
        _exit = exit;
        DataContext = viewModel;
        InitializeComponent();

        RefreshPinnedApps();
        AppLauncherStore.Changed += OnLauncherChanged;
        Closed += (_, _) => AppLauncherStore.Changed -= OnLauncherChanged;
        Loaded += (_, _) => PositionAtBottomCenter();
        SizeChanged += (_, _) => PositionAtBottomCenter();
    }

    private void RefreshPinnedApps()
    {
        PinnedAppsList.ItemsSource = new AppLauncherStore().Load().Take(4).ToList();
    }

    private void OnLauncherChanged(object? sender, EventArgs e)
    {
        Dispatcher.Invoke(RefreshPinnedApps);
    }

    private void PositionAtBottomCenter()
    {
        IReadOnlyList<MonitorInfoModel> monitors = MonitorService.GetMonitors();
        MonitorInfoModel primary = MonitorService.ResolveMonitor(monitors, null);
        Rect work = primary.WorkAreaDip;

        Left = work.Left + Math.Max(0, (work.Width - ActualWidth) / 2.0);
        Top = work.Top + Math.Max(0, work.Height - ActualHeight - 12);
    }

    private void OnHomeClick(object sender, RoutedEventArgs e)
    {
        _onOpenHome();
    }

    private void OnToggleEditClick(object sender, RoutedEventArgs e)
    {
        _viewModel.Widgets.IsEditMode = !_viewModel.Widgets.IsEditMode;
    }

    private void OnToggleWidgetsClick(object sender, RoutedEventArgs e)
    {
        _toggleWidgets();
    }

    private void OnExitClick(object sender, RoutedEventArgs e)
    {
        _exit();
    }

    private void OnPinnedAppClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: string target } ||
            string.IsNullOrWhiteSpace(target))
        {
            return;
        }

        if (AppLauncherStore.TryLaunch(target, out string? error))
        {
            DockErrorText.Text = string.Empty;
            DockErrorText.Visibility = Visibility.Collapsed;
        }
        else
        {
            DockErrorText.Text = error ?? "Could not start the app.";
            DockErrorText.Visibility = Visibility.Visible;
        }
    }
}
