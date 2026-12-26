using System.Diagnostics;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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
        if (item is null || string.IsNullOrWhiteSpace(item.Target))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(item.Target) { UseShellExecute = true });
        }
        catch
        {
            // Ignore invalid/unavailable launch targets without crashing the widget host.
        }
    }

    [RelayCommand]
    private void AddApp()
    {
        if (string.IsNullOrWhiteSpace(NewAppName) || string.IsNullOrWhiteSpace(NewAppTarget))
        {
            return;
        }

        Apps.Add(new PinnedAppItem(NewAppName.Trim(), NewAppTarget.Trim()));
        NewAppName = string.Empty;
        NewAppTarget = string.Empty;
        _store.Save(Apps);
    }

    [RelayCommand]
    private void RemoveApp(PinnedAppItem? item)
    {
        if (item is null)
        {
            return;
        }

        if (Apps.Remove(item))
        {
            _store.Save(Apps);
        }
    }
}
