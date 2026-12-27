using System.Windows;
using Shell.Theme.Windows;

namespace Shell.Files.Views;

public partial class ConfirmFileDialog : GlassWindow
{
    public ConfirmFileDialog(string title, string heading, string detail, string confirmLabel = "Confirm")
    {
        Title = title;
        Heading = heading;
        Detail = detail;
        ConfirmLabel = confirmLabel;
        DataContext = this;
        InitializeComponent();
    }

    public string Heading { get; }
    public string Detail { get; }
    public string ConfirmLabel { get; }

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
