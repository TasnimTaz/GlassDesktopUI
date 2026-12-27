using System.Windows;
using Shell.Theme.Windows;

namespace Shell.Monitor.Views;

public partial class ConfirmEndTaskWindow : GlassWindow
{
    public ConfirmEndTaskWindow(string processName, int pid)
    {
        PromptText = $"End \"{processName}\" (PID {pid})?";
        DataContext = this;
        InitializeComponent();
    }

    public string PromptText { get; }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
