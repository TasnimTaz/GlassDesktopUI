using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Shell.Widgets.Interfaces;

namespace Shell.Widgets.Widgets.AppLauncher;

/// <summary>
/// Launches pinned desktop apps and Windows settings shortcuts, with edit-mode add/remove.
/// </summary>
public sealed partial class AppLauncherWidgetViewModel : ObservableObject, IWidget
{
    private readonly AppLauncherStore _store;
    private AppLauncherView? _view;

    [ObservableProperty] private ObservableCollection<PinnedAppItem> _apps;
    [ObservableProperty] private string _newAppName = string.Empty;
    [ObservableProperty] private string _newAppTarget = string.Empty;
    [ObservableProperty] private string _errorMessage = string.Empty;
    [ObservableProperty] private bool _isEditMode;

    public AppLauncherWidgetViewModel(AppLauncherStore? store = null)
    {
        _store = store ?? new AppLauncherStore();
        _apps = new ObservableCollection<PinnedAppItem>(_store.Load());
    }

    public string Id => "app-launcher";
    public string Title => "App Launcher";
    public TimeSpan? RefreshInterval => null;

    public FrameworkElement View => _view ??= new AppLauncherView { DataContext = this };

    public Task RefreshAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    [RelayCommand]
    private void Launch(PinnedAppItem? item)
    {
        if (item is null)
        {
            return;
        }

        if (AppLauncherStore.TryLaunch(item.Target, out string? error))
        {
            ErrorMessage = string.Empty;
        }
        else
        {
            ErrorMessage = error ?? "Could not start the app.";
        }
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void Browse()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose an app to pin",
            Filter = "Applications (*.exe;*.lnk;*.bat;*.cmd;*.msi;*.url)|*.exe;*.lnk;*.bat;*.cmd;*.msi;*.url|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        string target = dialog.FileName;
        string name = Path.GetFileNameWithoutExtension(target);
        AddPinnedApp(name, target);
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void AddApp()
    {
        AddPinnedApp(NewAppName, NewAppTarget);
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void RemoveApp(PinnedAppItem? item)
    {
        if (item is null || !IsEditMode)
        {
            return;
        }

        if (Apps.Remove(item))
        {
            ErrorMessage = string.Empty;
            _store.Save(Apps);
        }
    }

    private bool CanEdit() => IsEditMode;

    private void AddPinnedApp(string? name, string? target)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(target))
        {
            ErrorMessage = "Enter both a name and a target, or use Browse to pick an app.";
            return;
        }

        Apps.Add(new PinnedAppItem(name.Trim(), target.Trim()));
        NewAppName = string.Empty;
        NewAppTarget = string.Empty;
        ErrorMessage = string.Empty;
        _store.Save(Apps);
    }

    partial void OnIsEditModeChanged(bool value)
    {
        BrowseCommand.NotifyCanExecuteChanged();
        AddAppCommand.NotifyCanExecuteChanged();
        RemoveAppCommand.NotifyCanExecuteChanged();
    }
}
