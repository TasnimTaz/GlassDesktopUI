using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Shell.Files.Helpers;
using Shell.Files.Models;
using Shell.Files.Services;

namespace Shell.Files.ViewModels;

/// <summary>
/// ViewModel for the File Manager: Quick Access, drives, history navigation,
/// breadcrumbs, async enumeration, search, and Recycle Bin-only delete.
/// </summary>
public sealed partial class FileManagerViewModel : ObservableObject, IDisposable
{
    private readonly FileBrowserService _browser;
    private readonly Stack<string> _backStack = new();
    private readonly Stack<string> _forwardStack = new();
    private CancellationTokenSource? _loadCts;
    private string? _clipboardPath;
    private bool _clipboardIsMove;
    private bool _disposed;

    [ObservableProperty] private string _currentPath = string.Empty;
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _errorMessage = string.Empty;
    [ObservableProperty] private string _statusMessage = "Ready";
    [ObservableProperty] private FileEntry? _selectedEntry;
    [ObservableProperty] private ObservableCollection<QuickAccessItem> _quickAccess = new();
    [ObservableProperty] private ObservableCollection<DriveEntry> _drives = new();
    [ObservableProperty] private ObservableCollection<BreadcrumbSegment> _breadcrumbs = new();
    [ObservableProperty] private ObservableCollection<FileEntry> _entries = new();

    public FileManagerViewModel(FileBrowserService browser)
    {
        ArgumentNullException.ThrowIfNull(browser);
        _browser = browser;

        QuickAccess = new ObservableCollection<QuickAccessItem>(_browser.GetQuickAccess());
        Drives = new ObservableCollection<DriveEntry>(_browser.GetDrives());

        string initial = QuickAccess.FirstOrDefault()?.FullPath
            ?? Drives.FirstOrDefault()?.RootPath
            ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        _ = NavigateToAsync(initial, recordHistory: false);
    }

    public Func<string, string, string, string?>? PromptTextCallback { get; set; }
    public Func<string, string, string, string, bool>? ConfirmCallback { get; set; }

    public bool CanGoBack => _backStack.Count > 0;
    public bool CanGoForward => _forwardStack.Count > 0;
    public bool CanGoUp => !string.IsNullOrEmpty(Path.GetDirectoryName(CurrentPath));
    public bool HasClipboard => !string.IsNullOrWhiteSpace(_clipboardPath);
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool IsEmpty => !IsLoading && !HasError && Entries.Count == 0;

    [RelayCommand]
    private async Task Navigate(string? path)
    {
        if (!string.IsNullOrWhiteSpace(path))
        {
            await NavigateToAsync(path, recordHistory: true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private async Task GoBack()
    {
        if (_backStack.Count == 0)
        {
            return;
        }

        _forwardStack.Push(CurrentPath);
        string previous = _backStack.Pop();
        await NavigateToAsync(previous, recordHistory: false);
    }

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private async Task GoForward()
    {
        if (_forwardStack.Count == 0)
        {
            return;
        }

        _backStack.Push(CurrentPath);
        string next = _forwardStack.Pop();
        await NavigateToAsync(next, recordHistory: false);
    }

    [RelayCommand(CanExecute = nameof(CanGoUp))]
    private async Task GoUp()
    {
        string? parent = Path.GetDirectoryName(CurrentPath);
        if (!string.IsNullOrEmpty(parent))
        {
            await NavigateToAsync(parent, recordHistory: true);
        }
    }

    [RelayCommand]
    private async Task Refresh()
    {
        Drives = new ObservableCollection<DriveEntry>(_browser.GetDrives());
        await LoadEntriesAsync();
    }

    [RelayCommand]
    private async Task OpenSelected()
    {
        if (SelectedEntry is null)
        {
            return;
        }

        if (SelectedEntry.IsDirectory)
        {
            await NavigateToAsync(SelectedEntry.FullPath, recordHistory: true);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(SelectedEntry.FullPath) { UseShellExecute = true });
            StatusMessage = $"Opened {SelectedEntry.Name}.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not open {SelectedEntry.Name}: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task NewFolder()
    {
        if (string.IsNullOrWhiteSpace(CurrentPath))
        {
            return;
        }

        string? name = PromptTextCallback?.Invoke("New Folder", "Enter folder name:", "New Folder");
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        FileOperationResult result = _browser.CreateFolder(CurrentPath, name);
        StatusMessage = result.Message;
        if (result.Success)
        {
            await LoadEntriesAsync();
        }
    }

    [RelayCommand]
    private async Task RenameSelected()
    {
        if (SelectedEntry is null)
        {
            StatusMessage = "Select an item to rename.";
            return;
        }

        string? newName = PromptTextCallback?.Invoke("Rename", $"Rename \"{SelectedEntry.Name}\" to:", SelectedEntry.Name);
        if (string.IsNullOrWhiteSpace(newName))
        {
            return;
        }

        FileOperationResult result = _browser.Rename(SelectedEntry.FullPath, newName);
        StatusMessage = result.Message;
        if (result.Success)
        {
            await LoadEntriesAsync();
        }
    }

    [RelayCommand]
    private void CopySelected()
    {
        if (SelectedEntry is null)
        {
            StatusMessage = "Select an item to copy.";
            return;
        }

        _clipboardPath = SelectedEntry.FullPath;
        _clipboardIsMove = false;
        OnPropertyChanged(nameof(HasClipboard));
        PasteCommand.NotifyCanExecuteChanged();
        StatusMessage = $"Copied \"{SelectedEntry.Name}\" to clipboard.";
    }

    [RelayCommand]
    private void MoveSelected()
    {
        if (SelectedEntry is null)
        {
            StatusMessage = "Select an item to move.";
            return;
        }

        _clipboardPath = SelectedEntry.FullPath;
        _clipboardIsMove = true;
        OnPropertyChanged(nameof(HasClipboard));
        PasteCommand.NotifyCanExecuteChanged();
        StatusMessage = $"Ready to move \"{SelectedEntry.Name}\". Navigate and click Paste.";
    }

    [RelayCommand(CanExecute = nameof(HasClipboard))]
    private async Task Paste()
    {
        if (string.IsNullOrWhiteSpace(_clipboardPath) || string.IsNullOrWhiteSpace(CurrentPath))
        {
            return;
        }

        string name = Path.GetFileName(_clipboardPath);
        if (string.IsNullOrEmpty(name))
        {
            StatusMessage = "Invalid clipboard item.";
            return;
        }

        string destTarget = Path.Combine(CurrentPath, name);
        if (FileOperationGuard.IsSubpathOrSame(destTarget, _clipboardPath) ||
            FileOperationGuard.IsSubpathOrSame(_clipboardPath, destTarget))
        {
            StatusMessage = "Cannot paste an item over or into itself.";
            return;
        }

        bool overwrite = false;
        if (FileOperationGuard.WouldOverwrite(destTarget))
        {
            bool confirmed = ConfirmCallback?.Invoke(
                "Confirm Overwrite",
                $"Replace \"{name}\"?",
                $"\"{name}\" already exists in {CurrentPath}. The existing item will be moved to the Recycle Bin first. Replace it?",
                "Replace") ?? false;
            if (!confirmed)
            {
                StatusMessage = "Operation cancelled.";
                return;
            }

            overwrite = true;
        }

        string source = _clipboardPath;
        string destination = CurrentPath;
        bool isMove = _clipboardIsMove;
        FileOperationResult result = await Task.Run(() => isMove
            ? _browser.Move(source, destination, overwrite)
            : _browser.Copy(source, destination, overwrite));

        StatusMessage = result.Message;
        if (result.Success)
        {
            if (_clipboardIsMove)
            {
                _clipboardPath = null;
                _clipboardIsMove = false;
                OnPropertyChanged(nameof(HasClipboard));
                PasteCommand.NotifyCanExecuteChanged();
            }

            await LoadEntriesAsync();
        }
    }

    [RelayCommand]
    private async Task DeleteSelected()
    {
        if (SelectedEntry is null)
        {
            StatusMessage = "Select an item to delete.";
            return;
        }

        string path = SelectedEntry.FullPath;
        if (!FileOperationGuard.CanUseRecycleBin(path))
        {
            StatusMessage = "Recycle Bin is unavailable on this drive; delete was blocked to prevent permanent loss.";
            return;
        }

        bool confirmed = ConfirmCallback?.Invoke(
            "Move to Recycle Bin",
            $"Move \"{SelectedEntry.Name}\" to the Recycle Bin?",
            "This item will be sent to the Windows Recycle Bin (no permanent delete).",
            "Recycle") ?? false;

        if (!confirmed)
        {
            StatusMessage = "Delete cancelled.";
            return;
        }

        FileOperationResult result = await Task.Run(() => _browser.SendToRecycleBin(path));
        StatusMessage = result.Message;
        if (result.Success)
        {
            await LoadEntriesAsync();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
    }

    partial void OnSearchQueryChanged(string value)
    {
        _ = LoadEntriesAsync();
    }

    private async Task NavigateToAsync(string path, bool recordHistory)
    {
        if (!Directory.Exists(path))
        {
            StatusMessage = $"Folder not found: {path}";
            return;
        }

        if (recordHistory && !string.IsNullOrWhiteSpace(CurrentPath) &&
            !string.Equals(CurrentPath, path, StringComparison.OrdinalIgnoreCase))
        {
            _backStack.Push(CurrentPath);
            _forwardStack.Clear();
        }

        CurrentPath = Path.GetFullPath(path);
        Breadcrumbs = new ObservableCollection<BreadcrumbSegment>(PathBreadcrumb.Split(CurrentPath));

        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
        OnPropertyChanged(nameof(CanGoUp));
        GoBackCommand.NotifyCanExecuteChanged();
        GoForwardCommand.NotifyCanExecuteChanged();
        GoUpCommand.NotifyCanExecuteChanged();

        await LoadEntriesAsync();
    }

    private async Task LoadEntriesAsync()
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        var cts = new CancellationTokenSource();
        _loadCts = cts;

        IsLoading = true;
        ErrorMessage = string.Empty;
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(IsEmpty));
        try
        {
            IReadOnlyList<FileEntry> items = await _browser.EnumerateAsync(CurrentPath, SearchQuery, cts.Token);
            if (!cts.IsCancellationRequested && !_disposed)
            {
                Entries = new ObservableCollection<FileEntry>(items);
                StatusMessage = $"{items.Count} items";
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer navigation/search.
        }
        catch (Exception ex)
        {
            if (!cts.IsCancellationRequested && !_disposed)
            {
                Entries = new ObservableCollection<FileEntry>();
                ErrorMessage = $"Could not read folder: {ex.Message}";
                StatusMessage = ErrorMessage;
                OnPropertyChanged(nameof(HasError));
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
        finally
        {
            if (!cts.IsCancellationRequested)
            {
                IsLoading = false;
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }
}
