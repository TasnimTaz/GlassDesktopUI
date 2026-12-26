using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Shell.App.ViewModels;
using Shell.App.Views;
using Shell.Core.Interfaces;
using Shell.Core.Models;
using Shell.Core.Services;
using Shell.Core.Stores;
using Shell.Theme;
using Shell.Widgets.Host;
using Shell.Widgets.Interfaces;
using Shell.Widgets.Services;
using Shell.Widgets.Stores;
using Shell.Widgets.Widgets.Calendar;
using Shell.Widgets.Widgets.Clock;

namespace Shell.App;

public partial class App : Application
{
    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var collection = new ServiceCollection();
        collection.AddSingleton<ISettingsStore>(new JsonSettingsStore());
        collection.AddSingleton<IWidgetLayoutStore>(new JsonWidgetLayoutStore());
        collection.AddSingleton<IWallpaperService, WallpaperService>();
        collection.AddSingleton<IPaletteService, PaletteService>();
        collection.AddSingleton<WallpaperBackdropService>();
        collection.AddSingleton<ThemeManager>();
        collection.AddSingleton(new WidgetDescriptor("clock", "Clock", 260, 125, () => new ClockWidgetViewModel()));
        collection.AddSingleton(new WidgetDescriptor("calendar", "Calendar", 260, 260, () => new CalendarWidgetViewModel()));
        collection.AddSingleton<WidgetHost>();
        collection.AddSingleton<WidgetManagerViewModel>();
        collection.AddSingleton<DemoViewModel>();
        collection.AddTransient<DemoWindow>();

        _services = collection.BuildServiceProvider();

        ISettingsStore settingsStore = _services.GetRequiredService<ISettingsStore>();
        AppSettings settings = settingsStore.Load();
        _services.GetRequiredService<ThemeManager>().Apply(WallpaperPalette.Fallback(), settings);

        DemoViewModel viewModel = _services.GetRequiredService<DemoViewModel>();
        _ = viewModel.InitializeAsync();
        _ = _services.GetRequiredService<WidgetHost>().InitializeAsync();

        var window = _services.GetRequiredService<DemoWindow>();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.GetService<WidgetManagerViewModel>()?.Dispose();
        _services?.GetService<WidgetHost>()?.Dispose();
        _services?.GetService<WallpaperBackdropService>()?.Dispose();
        _services?.GetService<DemoViewModel>()?.Dispose();
        _services?.GetService<IWallpaperService>()?.Dispose();
        _services?.Dispose();
        base.OnExit(e);
    }
}
