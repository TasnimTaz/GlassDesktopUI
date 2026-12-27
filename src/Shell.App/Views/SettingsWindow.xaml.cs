using Shell.App.ViewModels;
using Shell.Theme.Windows;

namespace Shell.App.Views;

public partial class SettingsWindow : GlassWindow
{
    public SettingsWindow(SettingsViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
