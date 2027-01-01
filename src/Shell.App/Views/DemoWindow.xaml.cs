using System.ComponentModel;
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

    public bool AllowClose { get; set; }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnClosing(e);
    }
}
