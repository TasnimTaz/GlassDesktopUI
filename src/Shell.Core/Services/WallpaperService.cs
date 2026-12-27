using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Shell.Core.Interfaces;
using Shell.Core.Models;

namespace Shell.Core.Services;

/// <summary>
/// Reads the current Windows wallpaper path, listens for wallpaper changes and
/// supports a manual image override without modifying the system wallpaper.
/// </summary>
public sealed class WallpaperService : IWallpaperService
{
    private const int SpiGetDeskWallpaper = 0x0073;
    private readonly ISettingsStore _settingsStore;
    private readonly SynchronizationContext? _uiContext;
    private string _currentPath;
    private string _lastSystemPath;
    private bool _isManual;
    private bool _disposed;

    public WallpaperService(ISettingsStore settingsStore, SynchronizationContext? uiContext = null)
    {
        ArgumentNullException.ThrowIfNull(settingsStore);
        _settingsStore = settingsStore;
        _uiContext = uiContext ?? SynchronizationContext.Current;

        AppSettings settings = _settingsStore.Load();
        string systemPath = ResolveReadablePath(ReadSystemWallpaperPath());
        _lastSystemPath = systemPath;

        if (!string.IsNullOrWhiteSpace(settings.ManualWallpaperPath)
            && File.Exists(settings.ManualWallpaperPath))
        {
            _currentPath = settings.ManualWallpaperPath;
            _isManual = true;
        }
        else
        {
            _currentPath = systemPath;
            _isManual = false;
        }

        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public string CurrentPath => _currentPath;

    public bool IsManual => _isManual;

    public event EventHandler<WallpaperChangedEventArgs>? Changed;

    public string? PickManualImage()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Pick a wallpaper image for the glass theme",
            Filter = "Image files (*.png;*.jpg;*.jpeg;*.bmp;*.webp)|*.png;*.jpg;*.jpeg;*.bmp;*.webp|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog() != true)
        {
            return null;
        }

        AppSettings settings = _settingsStore.Load();
        settings.ManualWallpaperPath = dialog.FileName;
        _settingsStore.Save(settings);

        Update(dialog.FileName, isManual: true);
        return dialog.FileName;
    }

    public void Refresh()
    {
        string newPath = ResolveReadablePath(ReadSystemWallpaperPath());
        _lastSystemPath = newPath;
        Update(newPath, isManual: false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.Desktop)
        {
            return;
        }

        string newPath = ResolveReadablePath(ReadSystemWallpaperPath());

        // Any desktop preference change (taskbar, theme, etc.) can fire this event without
        // changing the wallpaper. Do not discard the user's manual image in that case.
        if (_isManual && string.Equals(newPath, _lastSystemPath, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _lastSystemPath = newPath;

        // A new system wallpaper takes precedence over a previous manual override.
        if (_isManual)
        {
            AppSettings settings = _settingsStore.Load();
            settings.ManualWallpaperPath = null;
            _settingsStore.Save(settings);
        }

        Update(newPath, isManual: false);
    }

    private void Update(string path, bool isManual)
    {
        _currentPath = path;
        _isManual = isManual;
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        var args = new WallpaperChangedEventArgs(_currentPath, _isManual);
        if (_uiContext is not null && !ReferenceEquals(SynchronizationContext.Current, _uiContext))
        {
            _uiContext.Post(_ => Changed?.Invoke(this, args), null);
        }
        else
        {
            Changed?.Invoke(this, args);
        }
    }

    private static string ReadSystemWallpaperPath()
    {
        var buffer = new StringBuilder(1024);
        try
        {
            int result = SystemParametersInfo(SpiGetDeskWallpaper, buffer.Capacity, buffer, 0);
            return result != 0 ? buffer.ToString() : string.Empty;
        }
        catch (DllNotFoundException) { return string.Empty; }
        catch (EntryPointNotFoundException) { return string.Empty; }
    }

    private static string ResolveReadablePath(string path)
    {
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            return path;
        }

        // Slideshow / transcoded wallpapers often expose no readable path via SPI.
        string transcoded = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"Microsoft\Windows\Themes\TranscodedWallpaper");

        return File.Exists(transcoded) ? transcoded : path;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int SystemParametersInfo(
        int uiAction,
        int uiParam,
        StringBuilder pvParam,
        int fWinIni);
}
