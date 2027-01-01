using Shell.App.Services;
using Shell.Widgets.Models;
using Shell.Widgets.Widgets.AppLauncher;
using Shell.Widgets.Services;
using Shell.Widgets.Windows;
using Xunit;

namespace Shell.Tests;

public sealed class SettingsAndImportTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(),
        "GlassDesktopUI_Day4Tests_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void StartupShortcutService_CreatesAndRemovesShortcutInStartupFolder()
    {
        Directory.CreateDirectory(_tempDir);
        string fakeExe = Path.Combine(_tempDir, "GlassDesktopUI.exe");
        File.WriteAllText(fakeExe, "stub");

        var service = new StartupShortcutService(_tempDir, fakeExe);
        Assert.False(service.IsEnabled());

        Assert.True(service.SetEnabled(true));
        Assert.True(service.IsEnabled());
        Assert.True(File.Exists(service.ShortcutPath));

        Assert.True(service.SetEnabled(false));
        Assert.False(service.IsEnabled());
        Assert.False(File.Exists(service.ShortcutPath));
    }

    [Fact]
    public void WidgetLayoutImportExport_ValidatesAndClampsToMonitorWorkArea()
    {
        Directory.CreateDirectory(_tempDir);
        string file = Path.Combine(_tempDir, "layout.json");

        var raw = new WidgetSettings
        {
            Locked = false,
            EditMode = true,
            GridSize = 99, // invalid -> should sanitize to default 8
            Layouts = new List<WidgetLayout>
            {
                new("clock", 5000, 5000, 260, 125, @"\\.\DISPLAY9")
            }
        };

        WidgetLayoutImportExportService.ExportToFile(file, raw);

        var monitors = new List<MonitorInfoModel>
        {
            new(@"\\.\DISPLAY1", true, new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1040), 1.0)
        };

        LayoutImportResult imported = WidgetLayoutImportExportService.ImportFromFile(file, monitors);
        Assert.True(imported.Success);
        Assert.NotNull(imported.Settings);
        Assert.Equal(WidgetSettings.DefaultGridSize, imported.Settings!.GridSize);

        WidgetLayout clock = Assert.Single(imported.Settings.Layouts);
        Assert.Equal(@"\\.\DISPLAY1", clock.Monitor);
        Assert.Equal(1920 - WidgetWindow.MinWidgetWidth, clock.X);
        Assert.Equal(1040 - WidgetWindow.MinWidgetHeight, clock.Y);
        Assert.Equal(WidgetWindow.MinWidgetHeight, clock.H);
    }

    [Fact]
    public void WidgetLayoutImportExport_CorruptFile_ReturnsFailure()
    {
        Directory.CreateDirectory(_tempDir);
        string file = Path.Combine(_tempDir, "bad.json");
        File.WriteAllText(file, "{ bad json");

        LayoutImportResult result = WidgetLayoutImportExportService.ImportFromFile(file);
        Assert.False(result.Success);
        Assert.Null(result.Settings);
    }

    [Fact]
    public void TrayNoticeService_ShowsOnceAndPersistsFlag()
    {
        string flag = Path.Combine(_tempDir, "tray-notice-shown.txt");
        var service = new TrayNoticeService(flag);

        Assert.True(service.ShouldShow());
        service.MarkShown();
        Assert.True(File.Exists(flag));
        Assert.False(new TrayNoticeService(flag).ShouldShow());
    }

    [Fact]
    public void SingleInstanceService_SecondLaunchSignalsRunningInstance()
    {
        string suffix = Guid.NewGuid().ToString("N");
        string mutexName = $@"Local\GlassDesktopUI.Test.{suffix}";
        string pipeName = $@"Local\GlassDesktopUI.TestPipe.{suffix}";
        using var activated = new ManualResetEventSlim(false);

        using var first = new SingleInstanceService(mutexName, pipeName, () => activated.Set());
        Assert.True(first.TryAcquire());

        // Wait briefly for the listener pipe to be ready.
        for (int i = 0; i < 30 && !activated.IsSet; i++)
        {
            var probe = new SingleInstanceService(mutexName, pipeName);
            Assert.False(probe.TryAcquire());
            probe.Dispose();
            if (probe.SignalRunningInstance())
            {
                break;
            }

            Thread.Sleep(50);
        }

        Assert.True(activated.Wait(TimeSpan.FromSeconds(3)));
    }

    [Fact]
    public void WelcomeService_ShowsOnlyUntilCompleted()
    {
        string flag = Path.Combine(_tempDir, "welcome-completed.txt");
        var service = new WelcomeService(flag);

        Assert.True(service.ShouldShow());
        service.MarkCompleted();
        Assert.True(File.Exists(flag));
        Assert.False(service.ShouldShow());
    }

    [Fact]
    public void AppLauncherStore_SaveRaisesChangedAndTryLaunchReportsError()
    {
        var store = new AppLauncherStore(Path.Combine(_tempDir, "launcher.json"));
        int changedCount = 0;
        EventHandler handler = (_, _) => changedCount++;
        AppLauncherStore.Changed += handler;
        try
        {
            store.Save(new[] { new PinnedAppItem("Missing", "definitely-not-a-real-app-xyz.exe") });
            Assert.Equal(1, changedCount);
            Assert.Single(store.Load());

            Assert.False(AppLauncherStore.TryLaunch("definitely-not-a-real-app-xyz.exe", out string? error));
            Assert.Contains("Could not start", error);
            Assert.False(AppLauncherStore.TryLaunch(null, out error));
            Assert.Contains("No launch target", error);
        }
        finally
        {
            AppLauncherStore.Changed -= handler;
        }
    }
}
