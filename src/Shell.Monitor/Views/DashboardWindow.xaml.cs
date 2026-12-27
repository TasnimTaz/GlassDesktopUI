using System.ComponentModel;
using System.Windows;
using Shell.Monitor.ViewModels;
using Shell.Theme.Windows;

namespace Shell.Monitor.Views;

public partial class DashboardWindow : GlassWindow
{
    private readonly DashboardViewModel _viewModel;

    public DashboardWindow(DashboardViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _viewModel = viewModel;
        DataContext = viewModel;

        _viewModel.ConfirmEndTaskCallback = row =>
        {
            var dialog = new ConfirmEndTaskWindow(row.Name, row.Pid) { Owner = this };
            return dialog.ShowDialog() == true;
        };

        InitializeComponent();

        Loaded += OnLoaded;
        StateChanged += OnWindowStateChanged;
        Closing += OnClosing;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (WindowState != WindowState.Minimized)
        {
            _viewModel.StartSampling();
        }
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized)
        {
            _viewModel.StopSampling();
        }
        else if (IsVisible)
        {
            _viewModel.StartSampling();
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        _viewModel.StopSampling();
    }
}
