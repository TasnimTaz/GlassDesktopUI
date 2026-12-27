using System.Windows.Input;
using Shell.Files.ViewModels;
using Shell.Theme.Windows;

namespace Shell.Files.Views;

public partial class FileManagerWindow : GlassWindow
{
    private readonly FileManagerViewModel _viewModel;

    public FileManagerWindow(FileManagerViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _viewModel = viewModel;
        DataContext = viewModel;

        _viewModel.PromptTextCallback = (title, prompt, initial) =>
        {
            var dialog = new FilePromptDialog(title, prompt, initial) { Owner = this };
            return dialog.ShowDialog() == true ? dialog.InputText : null;
        };

        _viewModel.ConfirmCallback = (title, heading, detail, confirmLabel) =>
        {
            var dialog = new ConfirmFileDialog(title, heading, detail, confirmLabel) { Owner = this };
            return dialog.ShowDialog() == true;
        };

        InitializeComponent();
    }

    private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.OpenSelectedCommand.CanExecute(null))
        {
            _viewModel.OpenSelectedCommand.Execute(null);
        }
    }
}
