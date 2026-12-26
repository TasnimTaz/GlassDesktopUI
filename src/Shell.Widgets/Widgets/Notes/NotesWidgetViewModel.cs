using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using Shell.Widgets.Interfaces;

namespace Shell.Widgets.Widgets.Notes;

/// <summary>
/// Quick-notes widget with 300ms debounced auto-save to notes.json.
/// </summary>
public sealed partial class NotesWidgetViewModel : ObservableObject, IWidget, IDisposable
{
    public const int DebounceMilliseconds = 300;

    private readonly NotesStore _store;
    private NotesView? _view;
    private CancellationTokenSource? _saveCts;
    private bool _suppressSave;
    private bool _disposed;

    [ObservableProperty] private string _text = string.Empty;

    public NotesWidgetViewModel(NotesStore? store = null)
    {
        _store = store ?? new NotesStore();
        _suppressSave = true;
        _text = _store.Load();
        _suppressSave = false;
    }

    public string Id => "notes";
    public string Title => "Notes";
    public TimeSpan? RefreshInterval => null;

    public FrameworkElement View => _view ??= new NotesView { DataContext = this };

    public Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        _suppressSave = true;
        Text = _store.Load();
        _suppressSave = false;
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _saveCts?.Cancel();
        _saveCts?.Dispose();
        _saveCts = null;
        _store.Save(Text);
    }

    partial void OnTextChanged(string value)
    {
        if (_suppressSave || _disposed)
        {
            return;
        }

        _saveCts?.Cancel();
        _saveCts?.Dispose();
        var cts = new CancellationTokenSource();
        _saveCts = cts;
        _ = SaveDebouncedAsync(value, cts.Token);
    }

    private async Task SaveDebouncedAsync(string value, CancellationToken token)
    {
        try
        {
            await Task.Delay(DebounceMilliseconds, token);
            if (!token.IsCancellationRequested && !_disposed)
            {
                _store.Save(value);
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer edit.
        }
    }
}
