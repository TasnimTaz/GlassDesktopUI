using System.Windows;
using Shell.Theme.Windows;

namespace Shell.Files.Views;

public partial class FilePromptDialog : GlassWindow
{
    public FilePromptDialog(string title, string promptText, string initialValue = "")
    {
        Title = title;
        PromptText = promptText;
        InputText = initialValue;
        DataContext = this;
        InitializeComponent();
        Loaded += (_, _) =>
        {
            InputBox.Focus();
            InputBox.SelectAll();
        };
    }

    public string PromptText { get; }
    public string InputText { get; set; }

    private void OnOkClick(object sender, RoutedEventArgs e)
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
