using System.ComponentModel;
using System.Windows;
using Shell.App.Services;
using Shell.App.ViewModels;
using Shell.Theme.Windows;

namespace Shell.App.Views;

public partial class DemoWindow : GlassWindow
{
    private readonly TrayNoticeService _trayNotice;

    public DemoWindow(DemoViewModel viewModel, TrayNoticeService trayNotice)
    {
        InitializeComponent();
        DataContext = viewModel;
        _trayNotice = trayNotice;
    }

    public bool AllowClose { get; set; }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            Hide();

            if (_trayNotice.ShouldShow())
            {
                _trayNotice.MarkShown();
                System.Windows.MessageBox.Show(
                    this,
                    "Glass Desktop UI is still running in the system tray.\n\n" +
                    "Your widgets and dock remain active. To exit completely, " +
                    "right-click the tray icon and choose Exit, or click Exit on the dock.",
                    "Still running in the tray",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }

            return;
        }

        base.OnClosing(e);
    }
}
