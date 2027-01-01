using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Shell.Widgets.Windows;

namespace Shell.Widgets.Widgets.AppLauncher;

public partial class AppLauncherView : UserControl
{
    private WidgetWindow? _widgetWindow;
    private EventHandler? _editModeHandler;

    public AppLauncherView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _widgetWindow = Window.GetWindow(this) as WidgetWindow;
        if (_widgetWindow is null || DataContext is not AppLauncherWidgetViewModel vm)
        {
            return;
        }

        _editModeHandler = (_, _) => vm.IsEditMode = _widgetWindow.IsEditMode;
        DependencyPropertyDescriptor
            .FromProperty(WidgetWindow.IsEditModeProperty, typeof(WidgetWindow))
            .AddValueChanged(_widgetWindow, _editModeHandler);
        vm.IsEditMode = _widgetWindow.IsEditMode;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_widgetWindow is not null && _editModeHandler is not null)
        {
            DependencyPropertyDescriptor
                .FromProperty(WidgetWindow.IsEditModeProperty, typeof(WidgetWindow))
                .RemoveValueChanged(_widgetWindow, _editModeHandler);
        }

        _widgetWindow = null;
        _editModeHandler = null;
    }
}
