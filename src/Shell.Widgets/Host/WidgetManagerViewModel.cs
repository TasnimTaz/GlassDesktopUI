using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Shell.Widgets.Interfaces;

namespace Shell.Widgets.Host;

public sealed partial class WidgetToggleItem : ObservableObject
{
    private readonly Action<string, bool> _onChanged;

    [ObservableProperty] private bool _isEnabled;

    public WidgetToggleItem(string id, string title, bool isEnabled, Action<string, bool> onChanged)
    {
        Id = id;
        Title = title;
        _isEnabled = isEnabled;
        _onChanged = onChanged;
    }

    public string Id { get; }
    public string Title { get; }

    partial void OnIsEnabledChanged(bool value)
    {
        _onChanged(Id, value);
    }
}

/// <summary>
/// ViewModel exposing widget enablement, lock, edit mode, grid size, and layout actions.
/// </summary>
public sealed partial class WidgetManagerViewModel : ObservableObject, IDisposable
{
    private readonly WidgetHost _host;
    private bool _syncingFromHost;

    [ObservableProperty] private bool _isLocked;
    [ObservableProperty] private bool _isEditMode;
    [ObservableProperty] private bool _isGrid16;

    public WidgetManagerViewModel(WidgetHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;

        Items = new ObservableCollection<WidgetToggleItem>(
            _host.Descriptors.Select(d => new WidgetToggleItem(
                d.Id,
                d.Title,
                _host.IsWidgetEnabled(d.Id),
                (id, enabled) =>
                {
                    if (!_syncingFromHost)
                    {
                        _host.SetWidgetEnabled(id, enabled);
                    }
                })));

        _host.SettingsChanged += OnHostSettingsChanged;
        SyncFromHost();
    }

    public ObservableCollection<WidgetToggleItem> Items { get; }

    public string GridLabel => IsGrid16 ? "Grid: 16 DIP" : "Grid: 8 DIP";

    [RelayCommand]
    private void ResetLayout()
    {
        MessageBoxResult answer = MessageBox.Show(
            "Reset all widgets to their default positions and sizes?\n\nYour current layout will be replaced.",
            "Reset layout",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes)
        {
            _host.ResetLayout();
        }
    }

    [RelayCommand]
    private async Task RefreshBackdrop()
    {
        await _host.RefreshBackdropAsync();
    }

    [RelayCommand]
    private void ExitEditMode()
    {
        if (IsEditMode)
        {
            IsEditMode = false;
        }
    }

    public void Dispose()
    {
        _host.SettingsChanged -= OnHostSettingsChanged;
    }

    partial void OnIsLockedChanged(bool value)
    {
        if (!_syncingFromHost)
        {
            _host.SetLocked(value);
        }
    }

    partial void OnIsEditModeChanged(bool value)
    {
        if (!_syncingFromHost)
        {
            _host.SetEditMode(value);
        }
    }

    partial void OnIsGrid16Changed(bool value)
    {
        OnPropertyChanged(nameof(GridLabel));
        if (!_syncingFromHost)
        {
            _host.SetGridSize(value ? 16 : 8);
        }
    }

    private void OnHostSettingsChanged(object? sender, EventArgs e)
    {
        SyncFromHost();
    }

    private void SyncFromHost()
    {
        _syncingFromHost = true;
        try
        {
            IsLocked = _host.Settings.Locked;
            IsEditMode = _host.Settings.EditMode && !_host.Settings.Locked;
            IsGrid16 = Math.Abs(_host.Settings.GridSize - 16) < 0.1;

            foreach (WidgetToggleItem item in Items)
            {
                item.IsEnabled = _host.IsWidgetEnabled(item.Id);
            }
        }
        finally
        {
            _syncingFromHost = false;
        }
    }
}
