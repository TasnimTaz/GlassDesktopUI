using Shell.App.ViewModels;
using Shell.Theme.Windows;

namespace Shell.App.Views;

public partial class WelcomeWindow : GlassWindow
{
    public WelcomeWindow(WelcomeViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.CloseRequested += (_, _) => Close();
    }
}
