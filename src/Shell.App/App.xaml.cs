using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Shell.App.Services;
using Shell.App.ViewModels;
using Shell.App.Views;
using Shell.Core.Interfaces;
using Shell.Core.Models;
using Shell.Core.Services;
using Shell.Core.Stores;
using Shell.Files.Services;
using Shell.Files.ViewModels;
using Shell.Files.Views;
using Shell.Monitor.Interfaces;
using Shell.Monitor.Services;
using Shell.Monitor.ViewModels;
using Shell.Monitor.Views;
using Shell.Theme;
using Shell.Widgets.Host;
using Shell.Widgets.Interfaces;
using Shell.Widgets.Services;
using Shell.Widgets.Stores;
using Shell.Widgets.Widgets.AppLauncher;
using Shell.Widgets.Widgets.Calendar;
using Shell.Widgets.Widgets.Clock;
using Shell.Widgets.Widgets.CpuRam;
using Shell.Widgets.Widgets.Notes;

namespace Shell.App;

public partial class App : System.Windows.Application
{
    private readonly CrashLogger _crashLogger = new();
    private ServiceProvider? _services;
    private TrayIconService? _trayIcon;
    private DockWindow? _dockWindow;
    private EditModeBannerWindow? _editModeBanner;
    private DemoWindow? _homeWindow;
    private SingleInstanceService? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        var singleInstance = new SingleInstanceService(onActivate: () => Dispatcher.BeginInvoke(() =>
        {
            ActivateHome();
            if (_dockWindow is not null && !_dockWindow.IsVisible)
            {
                _dockWindow.Show();
            }

            _dockWindow?.Activate();
        }));
        if (!singleInstance.TryAcquire())
        {
            singleInstance.SignalRunningInstance();
            singleInstance.Dispose();
            Shutdown();
            return;
        }

        _singleInstance = singleInstance;

        var collection = new ServiceCollection();
        collection.AddSingleton(_crashLogger);
        collection.AddSingleton<ISettingsStore>(new JsonSettingsStore());
        collection.AddSingleton<IWidgetLayoutStore>(new JsonWidgetLayoutStore());
        collection.AddSingleton<IWallpaperService, WallpaperService>();
        collection.AddSingleton<IPaletteService, PaletteService>();
        collection.AddSingleton<ISystemMetricsService, SystemMetricsService>();
        collection.AddSingleton<IDashboardMetricsService, DashboardMetricsService>();
        collection.AddSingleton<IProcessMonitorService, ProcessMonitorService>();
        collection.AddSingleton<StartupShortcutService>();
        collection.AddSingleton<TrayNoticeService>();
        collection.AddSingleton<WelcomeService>();
        collection.AddSingleton<ShellIconService>();
        collection.AddSingleton<FileBrowserService>();
        collection.AddSingleton<WallpaperBackdropService>();
        collection.AddSingleton<ThemeManager>();
        collection.AddTransient<DashboardViewModel>();
        collection.AddTransient<DashboardWindow>();
        collection.AddTransient<FileManagerViewModel>();
        collection.AddTransient<FileManagerWindow>();
        collection.AddTransient<SettingsViewModel>();
        collection.AddTransient<SettingsWindow>();
        collection.AddSingleton(new WidgetDescriptor("clock", "Clock", 280, 160, () => new ClockWidgetViewModel()));
        collection.AddSingleton(new WidgetDescriptor("calendar", "Calendar", 280, 300, () => new CalendarWidgetViewModel()));
        collection.AddSingleton(sp => new WidgetDescriptor("cpu-ram", "CPU / RAM", 280, 160,
            () => new CpuRamWidgetViewModel(sp.GetRequiredService<ISystemMetricsService>())));
        collection.AddSingleton(new WidgetDescriptor("notes", "Notes", 280, 190, () => new NotesWidgetViewModel()));
        collection.AddSingleton(new WidgetDescriptor("app-launcher", "App Launcher", 300, 230, () => new AppLauncherWidgetViewModel()));
        collection.AddSingleton<WidgetHost>();
        collection.AddSingleton<WidgetManagerViewModel>();
        collection.AddSingleton<Func<DashboardWindow>>(sp => () => sp.GetRequiredService<DashboardWindow>());
        collection.AddSingleton<Func<FileManagerWindow>>(sp => () => sp.GetRequiredService<FileManagerWindow>());
        collection.AddSingleton<Func<SettingsWindow>>(sp => () => sp.GetRequiredService<SettingsWindow>());
        collection.AddSingleton<DemoViewModel>();
        collection.AddTransient<DemoWindow>();
        collection.AddTransient<WelcomeViewModel>();
        collection.AddTransient<WelcomeWindow>();

        _services = collection.BuildServiceProvider();

        ISettingsStore settingsStore = _services.GetRequiredService<ISettingsStore>();
        AppSettings settings = settingsStore.Load();
        _services.GetRequiredService<ThemeManager>().Apply(WallpaperPalette.Fallback(), settings);

        WidgetHost widgetHost = _services.GetRequiredService<WidgetHost>();
        _ = widgetHost.InitializeAsync();
        DemoViewModel viewModel = _services.GetRequiredService<DemoViewModel>();
        _ = viewModel.InitializeAsync();

        DemoWindow window = _services.GetRequiredService<DemoWindow>();
        _homeWindow = window;
        MainWindow = window;
        window.Show();

        _dockWindow = new DockWindow(
            viewModel,
            ActivateHome,
            viewModel.ToggleWidgets,
            () =>
            {
                window.AllowClose = true;
                Shutdown();
            });
        _dockWindow.Show();

        _editModeBanner = new EditModeBannerWindow(viewModel.Widgets);
        viewModel.Widgets.PropertyChanged += OnWidgetManagerPropertyChanged;
        UpdateEditModeBanner(viewModel.Widgets.IsEditMode);

        _trayIcon = new TrayIconService(
            onOpenControlCenter: ActivateHome,
            onOpenFiles: () => viewModel.OpenFileManagerCommand.Execute(null),
            onOpenDashboard: () => viewModel.OpenDashboardCommand.Execute(null),
            onOpenSettings: () => viewModel.OpenSettingsCommand.Execute(null),
            onToggleDock: () =>
            {
                if (_dockWindow.IsVisible)
                {
                    _dockWindow.Hide();
                }
                else
                {
                    _dockWindow.Show();
                    _dockWindow.Activate();
                }
            },
            onToggleWidgets: viewModel.ToggleWidgets,
            onToggleEditMode: () => viewModel.Widgets.IsEditMode = !viewModel.Widgets.IsEditMode,
            onExit: () =>
            {
                window.AllowClose = true;
                Shutdown();
            });

        WelcomeService welcomeService = _services.GetRequiredService<WelcomeService>();
        if (welcomeService.ShouldShow())
        {
            WelcomeWindow welcome = _services.GetRequiredService<WelcomeWindow>();
            welcome.Owner = window;
            welcome.ShowDialog();
        }

        string? pendingCrash = _crashLogger.GetLatestPendingCrashLog();
        if (!string.IsNullOrWhiteSpace(pendingCrash))
        {
            System.Windows.MessageBox.Show(
                window,
                "Glass Desktop UI recovered from an unexpected crash in the previous session.\n\n" +
                $"Crash log:\n{pendingCrash}\n\nLogs are stored in %AppData%\\GlassDesktopUI\\logs.",
                "Glass Desktop UI",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            _crashLogger.AcknowledgePendingCrashLogs();
        }
    }

    private void OnWidgetManagerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WidgetManagerViewModel.IsEditMode) &&
            sender is WidgetManagerViewModel widgets)
        {
            Dispatcher.Invoke(() => UpdateEditModeBanner(widgets.IsEditMode));
        }
    }

    private void UpdateEditModeBanner(bool visible)
    {
        if (_editModeBanner is null)
        {
            return;
        }

        if (visible && !_editModeBanner.IsVisible)
        {
            _editModeBanner.Show();
        }
        else if (!visible && _editModeBanner.IsVisible)
        {
            _editModeBanner.Hide();
        }
    }

    private void ActivateHome()
    {
        if (_homeWindow is null)
        {
            return;
        }

        if (_homeWindow.WindowState == WindowState.Minimized)
        {
            _homeWindow.WindowState = WindowState.Normal;
        }

        _homeWindow.Show();
        _homeWindow.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException -= OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;

        _trayIcon?.Dispose();
        _singleInstance?.Dispose();
        if (_services is not null)
        {
            _services.GetRequiredService<WidgetManagerViewModel>().PropertyChanged -= OnWidgetManagerPropertyChanged;
        }

        _editModeBanner?.Close();
        _dockWindow?.Close();
        _services?.GetService<IDashboardMetricsService>()?.Dispose();
        _services?.GetService<WidgetManagerViewModel>()?.Dispose();
        _services?.GetService<WidgetHost>()?.Dispose();
        _services?.GetService<WallpaperBackdropService>()?.Dispose();
        _services?.GetService<DemoViewModel>()?.Dispose();
        _services?.GetService<IWallpaperService>()?.Dispose();
        _services?.Dispose();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _crashLogger.WriteCrashLog("DispatcherUnhandledException", e.Exception);
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            _crashLogger.WriteCrashLog("AppDomain.UnhandledException", ex);
        }
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        _crashLogger.WriteCrashLog("TaskScheduler.UnobservedTaskException", e.Exception);
        e.SetObserved();
    }
}
