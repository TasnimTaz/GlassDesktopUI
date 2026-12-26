using Shell.App.ViewModels;
using Shell.Theme.Windows;

namespace Shell.App.Views;

public partial class DemoWindow : GlassWindow
{
    public DemoWindow(DemoViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
