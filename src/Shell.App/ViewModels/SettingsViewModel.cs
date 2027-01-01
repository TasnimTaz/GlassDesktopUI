using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Shell.App.Services;
using Shell.Core;
using Shell.Core.Interfaces;
using Shell.Core.Models;
using Shell.Theme;
using Shell.Widgets.Host;
using Shell.Widgets.Services;

namespace Shell.App.ViewModels;

public enum SettingsSection
{
    Appearance,
    Widgets,
    Shortcuts,
    System
}

/// <summary>
/// ViewModel for the Settings window: Appearance live preview, Widgets management,
/// Windows shortcuts, and Startup shortcut toggle.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject, IDisposable
{
    private readonly ISettingsStore _settingsStore;
    private readonly IPaletteService _paletteService;
    private readonly IWallpaperService _wallpaperService;
    private readonly ThemeManager _themeManager;
    private readonly WidgetHost _widgetHost;
    private readonly StartupShortcutService _startupService;
    private readonly AppSettings _settings;
    private WallpaperPalette _currentPalette = WallpaperPalette.Fallback();
    private bool _syncing;
    private bool _disposed;

    [ObservableProperty] private SettingsSection _activeSection = SettingsSection.Appearance;
    [ObservableProperty] private bool _isDarkTheme;
    [ObservableProperty] private bool _blurEnabled;
    [ObservableProperty] private double _glassOpacity;
    [ObservableProperty] private int _animationSpeedMs;
    [ObservableProperty] private string _accentOverrideHex = string.Empty;
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private string _statusMessage = "Ready";
    [ObservableProperty] private ObservableCollection<SwatchItem> _paletteSwatches = new();

    public SettingsViewModel(
        ISettingsStore settingsStore,
        IPaletteService paletteService,
        IWallpaperService wallpaperService,
        ThemeManager themeManager,
        WidgetHost widgetHost,
        WidgetManagerViewModel widgets,
        StartupShortcutService startupService)
    {
        _settingsStore = settingsStore;
        _paletteService = paletteService;
        _wallpaperService = wallpaperService;
        _themeManager = themeManager;
        _widgetHost = widgetHost;
        Widgets = widgets;
        _startupService = startupService;

        _settings = _settingsStore.Load();
        LoadFromSettings(_settings);

        _settingsStore.SettingsChanged += OnExternalSettingsChanged;
        _wallpaperService.Changed += OnWallpaperChanged;
        _ = LoadPaletteAsync();
    }

    public WidgetManagerViewModel Widgets { get; }

    public bool IsAppearanceSection => ActiveSection == SettingsSection.Appearance;
    public bool IsWidgetsSection => ActiveSection == SettingsSection.Widgets;
    public bool IsShortcutsSection => ActiveSection == SettingsSection.Shortcuts;
    public bool IsSystemSection => ActiveSection == SettingsSection.System;

    public string OpacityLabel => $"{GlassOpacity:P0}";
    public string AnimationSpeedLabel => $"{AnimationSpeedMs} ms";

    [RelayCommand]
    private void SelectSection(string? sectionName)
    {
        if (Enum.TryParse(sectionName, ignoreCase: true, out SettingsSection section))
        {
            ActiveSection = section;
        }
    }

    [RelayCommand]
    private void UseSwatchAccent(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return;
        }

        AccentOverrideHex = hex;
    }

    [RelayCommand]
    private void ClearAccentOverride()
    {
        AccentOverrideHex = string.Empty;
        _settings.AccentOverrideHex = null;
        SaveAndApply("Accent override cleared.");
    }

    [RelayCommand]
    private void ExportWidgetLayout()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export widget layout",
            Filter = "JSON files (*.json)|*.json",
            FileName = "glass-widgets-layout.json"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            WidgetLayoutImportExportService.ExportToFile(dialog.FileName, _widgetHost.Settings);
            StatusMessage = $"Exported widget layout to {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusMessage = $"Export failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void ImportWidgetLayout()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import widget layout",
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        LayoutImportResult result = WidgetLayoutImportExportService.ImportFromFile(dialog.FileName);
        if (!result.Success || result.Settings is null)
        {
            StatusMessage = result.Message;
            return;
        }

        _widgetHost.ImportSettings(result.Settings);
        StatusMessage = result.Message;
    }

    [RelayCommand]
    private void LaunchShortcut(string? target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            StatusMessage = $"Opened {target}.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not open {target}: {ex.Message}";
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _settingsStore.SettingsChanged -= OnExternalSettingsChanged;
        _wallpaperService.Changed -= OnWallpaperChanged;
    }

    private async void OnWallpaperChanged(object? sender, WallpaperChangedEventArgs e)
    {
        if (_syncing || _disposed)
        {
            return;
        }

        try
        {
            await LoadPaletteAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not refresh palette: {ex.Message}";
        }
    }

    partial void OnActiveSectionChanged(SettingsSection value)
    {
        OnPropertyChanged(nameof(IsAppearanceSection));
        OnPropertyChanged(nameof(IsWidgetsSection));
        OnPropertyChanged(nameof(IsShortcutsSection));
        OnPropertyChanged(nameof(IsSystemSection));
    }

    partial void OnIsDarkThemeChanged(bool value)
    {
        if (_syncing) return;
        _settings.Theme = value ? ThemeMode.Dark : ThemeMode.Light;
        SaveAndApply("Theme updated.");
    }

    partial void OnBlurEnabledChanged(bool value)
    {
        if (_syncing) return;
        _settings.BlurEnabled = value;
        SaveAndApply("Glass blur updated.");
    }

    partial void OnGlassOpacityChanged(double value)
    {
        OnPropertyChanged(nameof(OpacityLabel));
        if (_syncing) return;
        _settings.GlassOpacity = Math.Clamp(value, 0.55, 0.70);
        SaveAndApply("Glass opacity updated.");
    }

    partial void OnAnimationSpeedMsChanged(int value)
    {
        OnPropertyChanged(nameof(AnimationSpeedLabel));
        if (_syncing) return;
        _settings.AnimationSpeedMs = Math.Clamp(value, 40, 400);
        SaveAndApply($"Animation speed set to {_settings.AnimationSpeedMs} ms.");
    }

    partial void OnAccentOverrideHexChanged(string value)
    {
        if (_syncing) return;
        string trimmed = value?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(trimmed))
        {
            _settings.AccentOverrideHex = null;
            SaveAndApply("Accent override cleared.");
            return;
        }

        if (IsValidHex(trimmed))
        {
            _settings.AccentOverrideHex = trimmed;
            SaveAndApply($"Accent override set to {trimmed}.");
        }
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_syncing) return;
        bool ok = _startupService.SetEnabled(value);
        if (!ok)
        {
            _syncing = true;
            StartWithWindows = _startupService.IsEnabled();
            _syncing = false;
            StatusMessage = "Could not update Startup folder shortcut.";
            return;
        }

        _settings.StartWithWindows = value;
        _syncing = true;
        try
        {
            _settings.ManualWallpaperPath = _settingsStore.Load().ManualWallpaperPath;
            _settingsStore.Save(_settings);
        }
        finally
        {
            _syncing = false;
        }

        StatusMessage = value
            ? "Startup shortcut created in user Startup folder."
            : "Startup shortcut removed.";
    }

    private async Task LoadPaletteAsync()
    {
        _currentPalette = await _paletteService.ExtractAsync(_wallpaperService.CurrentPath);
        PaletteSwatches = new ObservableCollection<SwatchItem>(
            _currentPalette.Colors.Select(c => new SwatchItem(c.ToHex())));
        _themeManager.Apply(_currentPalette, _settings);
    }

    private void SaveAndApply(string status)
    {
        _syncing = true;
        try
        {
            _settings.ManualWallpaperPath = _settingsStore.Load().ManualWallpaperPath;
            _settingsStore.Save(_settings);
            _themeManager.Apply(_currentPalette, _settings);
            StatusMessage = status;
        }
        finally
        {
            _syncing = false;
        }
    }

    private void OnExternalSettingsChanged(object? sender, AppSettings updated)
    {
        if (_syncing || _disposed)
        {
            return;
        }

        LoadFromSettings(updated);
    }

    private void LoadFromSettings(AppSettings s)
    {
        _syncing = true;
        try
        {
            _settings.Theme = s.Theme;
            _settings.BlurEnabled = s.BlurEnabled;
            _settings.GlassOpacity = Math.Clamp(s.GlassOpacity, 0.55, 0.70);
            _settings.AccentOverrideHex = s.AccentOverrideHex;
            _settings.AnimationSpeedMs = Math.Clamp(s.AnimationSpeedMs, 40, 400);
            _settings.StartWithWindows = s.StartWithWindows;

            IsDarkTheme = _settings.Theme == ThemeMode.Dark;
            BlurEnabled = _settings.BlurEnabled;
            GlassOpacity = _settings.GlassOpacity;
            AnimationSpeedMs = _settings.AnimationSpeedMs;
            AccentOverrideHex = _settings.AccentOverrideHex ?? string.Empty;
            StartWithWindows = _settings.StartWithWindows && _startupService.IsEnabled();
        }
        finally
        {
            _syncing = false;
        }
    }

    private static bool IsValidHex(string hex)
    {
        string s = hex.StartsWith('#') ? hex[1..] : hex;
        if (s.Length != 6)
        {
            return false;
        }

        foreach (char c in s)
        {
            if (!Uri.IsHexDigit(c))
            {
                return false;
            }
        }

        return true;
    }
}
