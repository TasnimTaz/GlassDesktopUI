using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Shell.App.Services;
using Shell.Core.Interfaces;
using Shell.Widgets.Host;

namespace Shell.App.ViewModels;

/// <summary>
/// Three-step first-run welcome: wallpaper, widgets, and optional startup shortcut.
/// </summary>
public sealed partial class WelcomeViewModel : ObservableObject
{
    private readonly IWallpaperService _wallpaper;
    private readonly StartupShortcutService _startupService;
    private readonly WelcomeService _welcomeService;
    private readonly bool _initialStartWithWindows;

    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private string _wallpaperStatus = "Using your current Windows wallpaper.";

    public WelcomeViewModel(
        IWallpaperService wallpaper,
        StartupShortcutService startupService,
        WelcomeService welcomeService,
        WidgetManagerViewModel widgets)
    {
        _wallpaper = wallpaper;
        _startupService = startupService;
        _welcomeService = welcomeService;
        Widgets = widgets;
        _initialStartWithWindows = startupService.IsEnabled();
        StartWithWindows = _initialStartWithWindows;
    }

    public event EventHandler? CloseRequested;

    public WidgetManagerViewModel Widgets { get; }

    [RelayCommand]
    private void PickWallpaper()
    {
        string? path = _wallpaper.PickManualImage();
        if (path is not null)
        {
            WallpaperStatus = $"Selected: {Path.GetFileName(path)}";
        }
    }

    [RelayCommand]
    private void Finish()
    {
        Complete();
    }

    [RelayCommand]
    private void Skip()
    {
        Complete();
    }

    private void Complete()
    {
        if (StartWithWindows != _initialStartWithWindows)
        {
            _startupService.SetEnabled(StartWithWindows);
        }

        _welcomeService.MarkCompleted();
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }
}
