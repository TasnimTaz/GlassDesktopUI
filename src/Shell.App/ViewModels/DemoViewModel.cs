using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Diagnostics;
using Shell.App.Views;
using Shell.Core;
using Shell.Core.Interfaces;
using Shell.Core.Models;
using Shell.Core.Services;
using Shell.Files.ViewModels;
using Shell.Files.Views;
using Shell.Monitor.ViewModels;
using Shell.Monitor.Views;
using Shell.Theme;
using Shell.Widgets.Host;

namespace Shell.App.ViewModels;

public sealed record SwatchItem(string Hex);

public sealed partial class DemoViewModel : ObservableObject, IDisposable
{
    private readonly IWallpaperService _wallpaper;
    private readonly IPaletteService _palette;
    private readonly ISettingsStore _settingsStore;
    private readonly ThemeManager _theme;
    private readonly Func<DashboardWindow> _dashboardFactory;
    private readonly Func<FileManagerWindow> _fileManagerFactory;
    private readonly Func<SettingsWindow> _settingsFactory;
    private readonly CrashLogger _crashLogger;
    private readonly WidgetHost _widgetHost;
    private readonly AppSettings _settings;
    private DashboardWindow? _dashboardWindow;
    private FileManagerWindow? _fileManagerWindow;
    private SettingsWindow? _settingsWindow;
    private WallpaperPalette? _lastPalette;
    private CancellationTokenSource? _extractionCts;
    private bool _syncingSettings;
    private bool _disposed;

    [ObservableProperty] private bool _isDarkTheme;
    [ObservableProperty] private bool _blurEnabled;
    [ObservableProperty] private double _glassOpacity;
    [ObservableProperty] private string _wallpaperPath = "Detecting wallpaper...";
    [ObservableProperty] private string _statusMessage = "Ready";
    [ObservableProperty] private string _accentHex = "—";
    [ObservableProperty] private string _accentTextHex = "—";
    [ObservableProperty] private string _contrastRatio = "—";
    [ObservableProperty] private bool _isFallback;
    [ObservableProperty] private bool _hasPendingCrashNotice;
    [ObservableProperty] private string _crashNoticeText = string.Empty;
    [ObservableProperty] private ObservableCollection<SwatchItem> _swatches = new();

    public DemoViewModel(
        IWallpaperService wallpaper,
        IPaletteService palette,
        ISettingsStore settingsStore,
        ThemeManager theme,
        WidgetManagerViewModel widgets,
        WidgetHost widgetHost,
        Func<DashboardWindow> dashboardFactory,
        Func<FileManagerWindow> fileManagerFactory,
        Func<SettingsWindow> settingsFactory,
        CrashLogger crashLogger)
    {
        _wallpaper = wallpaper;
        _palette = palette;
        _settingsStore = settingsStore;
        _theme = theme;
        Widgets = widgets;
        _widgetHost = widgetHost;
        _dashboardFactory = dashboardFactory;
        _fileManagerFactory = fileManagerFactory;
        _settingsFactory = settingsFactory;
        _crashLogger = crashLogger;
        _settings = settingsStore.Load();

        _isDarkTheme = _settings.Theme == ThemeMode.Dark;
        _blurEnabled = _settings.BlurEnabled;
        _glassOpacity = Math.Clamp(_settings.GlassOpacity, 0.55, 0.70);

        string? pendingCrash = _crashLogger.GetLatestPendingCrashLog();
        if (!string.IsNullOrEmpty(pendingCrash))
        {
            HasPendingCrashNotice = true;
            CrashNoticeText = $"Previous session recorded a crash log: {Path.GetFileName(pendingCrash)}";
        }
    }

    public WidgetManagerViewModel Widgets { get; }

    public bool AreWidgetsVisible => _widgetHost.AreWidgetsVisible;

    public string ToggleWidgetsLabel => AreWidgetsVisible ? "Hide Widgets" : "Show Widgets";

    [RelayCommand]
    public void ToggleWidgets()
    {
        _widgetHost.SetAllWidgetsVisible(!_widgetHost.AreWidgetsVisible);
        OnPropertyChanged(nameof(AreWidgetsVisible));
        OnPropertyChanged(nameof(ToggleWidgetsLabel));
    }

    public async Task InitializeAsync()
    {
        _wallpaper.Changed += OnWallpaperChanged;
        _settingsStore.SettingsChanged += OnExternalSettingsChanged;
        await RefreshPaletteAsync(_wallpaper.CurrentPath);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _dashboardWindow?.Close();
        _fileManagerWindow?.Close();
        _settingsWindow?.Close();
        _wallpaper.Changed -= OnWallpaperChanged;
        _settingsStore.SettingsChanged -= OnExternalSettingsChanged;
        CancelExtraction();
        _extractionCts?.Dispose();
        _extractionCts = null;
    }

    [RelayCommand]
    private void PickWallpaper()
    {
        string? path = _wallpaper.PickManualImage();
        if (path is not null)
        {
            StatusMessage = $"Using manual image: {Path.GetFileName(path)}";
        }
    }

    [RelayCommand]
    private async Task RefreshPalette()
    {
        await RefreshPaletteAsync(_wallpaper.CurrentPath);
    }

    [RelayCommand]
    private void OpenDashboard()
    {
        if (_dashboardWindow is { IsLoaded: true })
        {
            if (_dashboardWindow.WindowState == System.Windows.WindowState.Minimized)
            {
                _dashboardWindow.WindowState = System.Windows.WindowState.Normal;
            }

            _dashboardWindow.Activate();
            return;
        }

        _dashboardWindow = _dashboardFactory();
        _dashboardWindow.Closed += (_, _) =>
        {
            (_dashboardWindow.DataContext as DashboardViewModel)?.Dispose();
            _dashboardWindow = null;
        };
        _dashboardWindow.Show();
    }

    [RelayCommand]
    private void OpenFileManager()
    {
        if (_fileManagerWindow is { IsLoaded: true })
        {
            if (_fileManagerWindow.WindowState == System.Windows.WindowState.Minimized)
            {
                _fileManagerWindow.WindowState = System.Windows.WindowState.Normal;
            }

            _fileManagerWindow.Activate();
            return;
        }

        _fileManagerWindow = _fileManagerFactory();
        _fileManagerWindow.Closed += (_, _) =>
        {
            (_fileManagerWindow.DataContext as FileManagerViewModel)?.Dispose();
            _fileManagerWindow = null;
        };
        _fileManagerWindow.Show();
    }

    [RelayCommand]
    private void DismissCrashNotice()
    {
        _crashLogger.AcknowledgePendingCrashLogs();
        HasPendingCrashNotice = false;
        CrashNoticeText = string.Empty;
    }

    [RelayCommand]
    private void OpenCrashLogsFolder()
    {
        try
        {
            Directory.CreateDirectory(_crashLogger.LogsDirectory);
            Process.Start(new ProcessStartInfo(_crashLogger.LogsDirectory) { UseShellExecute = true });
        }
        catch
        {
            // Ignore if Explorer cannot be launched.
        }
    }

    [RelayCommand]
    private void OpenSettings()
    {
        if (_settingsWindow is { IsLoaded: true })
        {
            if (_settingsWindow.WindowState == System.Windows.WindowState.Minimized)
            {
                _settingsWindow.WindowState = System.Windows.WindowState.Normal;
            }

            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = _settingsFactory();
        _settingsWindow.Closed += (_, _) =>
        {
            (_settingsWindow.DataContext as SettingsViewModel)?.Dispose();
            _settingsWindow = null;
        };
        _settingsWindow.Show();
    }

    partial void OnIsDarkThemeChanged(bool value)
    {
        if (_syncingSettings) return;
        _settings.Theme = value ? ThemeMode.Dark : ThemeMode.Light;
        SaveAndApply();
    }

    partial void OnBlurEnabledChanged(bool value)
    {
        if (_syncingSettings) return;
        _settings.BlurEnabled = value;
        SaveAndApply();
    }

    partial void OnGlassOpacityChanged(double value)
    {
        if (_syncingSettings) return;
        _settings.GlassOpacity = Math.Clamp(value, 0.55, 0.70);
        SaveAndApply();
    }

    private void SaveAndApply()
    {
        _syncingSettings = true;
        try
        {
            _settings.ManualWallpaperPath = _settingsStore.Load().ManualWallpaperPath;
            _settingsStore.Save(_settings);
            if (_lastPalette is not null)
            {
                _theme.Apply(_lastPalette, _settings);
            }
        }
        finally
        {
            _syncingSettings = false;
        }
    }

    private void OnExternalSettingsChanged(object? sender, AppSettings updated)
    {
        if (_syncingSettings || _disposed)
        {
            return;
        }

        _syncingSettings = true;
        try
        {
            _settings.Theme = updated.Theme;
            _settings.BlurEnabled = updated.BlurEnabled;
            _settings.GlassOpacity = Math.Clamp(updated.GlassOpacity, 0.55, 0.70);
            _settings.AccentOverrideHex = updated.AccentOverrideHex;
            _settings.AnimationSpeedMs = updated.AnimationSpeedMs;
            _settings.StartWithWindows = updated.StartWithWindows;

            IsDarkTheme = _settings.Theme == ThemeMode.Dark;
            BlurEnabled = _settings.BlurEnabled;
            GlassOpacity = _settings.GlassOpacity;

            if (_lastPalette is not null)
            {
                _theme.Apply(_lastPalette, _settings);
                UpdateAccentTelemetry(_lastPalette);
            }
        }
        finally
        {
            _syncingSettings = false;
        }
    }

    private void UpdateAccentTelemetry(WallpaperPalette palette)
    {
        Rgb? accentOverride = string.IsNullOrWhiteSpace(_settings.AccentOverrideHex)
            ? null
            : Rgb.FromHex(_settings.AccentOverrideHex);
        DerivedTokens tokens = ThemeManager.Derive(
            palette, _settings.Theme, _settings.GlassOpacity, _settings.BlurEnabled, accentOverride);

        AccentHex = tokens.Accent.ToHex();
        AccentTextHex = tokens.AccentText.ToHex();
        ContrastRatio = $"{ColorMath.ContrastRatio(tokens.AccentText, tokens.Accent):0.00}:1";
    }

    private async void OnWallpaperChanged(object? sender, WallpaperChangedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await RefreshPaletteAsync(e.Path);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not update theme: {ex.Message}";
        }
    }

    private async Task RefreshPaletteAsync(string path)
    {
        CancelExtraction();
        var cts = new CancellationTokenSource();
        _extractionCts = cts;

        WallpaperPath = string.IsNullOrWhiteSpace(path) ? "No wallpaper path available" : path;
        StatusMessage = "Extracting palette...";

        WallpaperPalette palette;
        try
        {
            palette = await _palette.ExtractAsync(path, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (cts.IsCancellationRequested || _disposed)
        {
            return;
        }

        _lastPalette = palette;
        _theme.Apply(palette, _settings);

        Swatches = new ObservableCollection<SwatchItem>(
            palette.Colors.Select(c => new SwatchItem(c.ToHex())));

        Rgb? accentOverride = string.IsNullOrWhiteSpace(_settings.AccentOverrideHex)
            ? null
            : Rgb.FromHex(_settings.AccentOverrideHex);
        DerivedTokens tokens = ThemeManager.Derive(
            palette, _settings.Theme, _settings.GlassOpacity, _settings.BlurEnabled, accentOverride);

        AccentHex = tokens.Accent.ToHex();
        AccentTextHex = tokens.AccentText.ToHex();
        ContrastRatio = $"{ColorMath.ContrastRatio(tokens.AccentText, tokens.Accent):0.00}:1";
        IsFallback = palette.IsFallback;
        StatusMessage = palette.IsFallback
            ? "Wallpaper image could not be read; using fallback palette."
            : _wallpaper.IsManual
                ? "Palette updated from manual wallpaper image."
                : "Palette updated from current Windows wallpaper.";
    }

    private void CancelExtraction()
    {
        if (_extractionCts is not null)
        {
            _extractionCts.Cancel();
            _extractionCts.Dispose();
        }
    }
}
