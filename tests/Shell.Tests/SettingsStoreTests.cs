using Shell.Core.Models;
using Shell.Core.Stores;
using Xunit;

namespace Shell.Tests;

public sealed class SettingsStoreTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsSettings()
    {
        string path = Path.Combine(Path.GetTempPath(), $"glass-settings-{Guid.NewGuid():N}", "settings.json");
        var store = new JsonSettingsStore(path);

        try
        {
            var settings = new AppSettings
            {
                Theme = ThemeMode.Light,
                ManualWallpaperPath = @"C:\Images\wallpaper.png",
                BlurEnabled = false,
                GlassOpacity = 0.68,
                AccentOverrideHex = "#FF8800",
                AnimationSpeedMs = 180,
                StartWithWindows = true
            };

            AppSettings? notified = null;
            store.SettingsChanged += (_, s) => notified = s;
            store.Save(settings);

            AppSettings loaded = store.Load();
            Assert.Equal(ThemeMode.Light, loaded.Theme);
            Assert.Equal(settings.ManualWallpaperPath, loaded.ManualWallpaperPath);
            Assert.False(loaded.BlurEnabled);
            Assert.Equal(0.68, loaded.GlassOpacity);
            Assert.Equal("#FF8800", loaded.AccentOverrideHex);
            Assert.Equal(180, loaded.AnimationSpeedMs);
            Assert.True(loaded.StartWithWindows);
            Assert.Same(settings, notified);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            string? directory = Path.GetDirectoryName(path);
            if (directory is not null && Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Load_MissingOrCorruptFile_ReturnsDefaults()
    {
        string missing = Path.Combine(Path.GetTempPath(), $"glass-absent-{Guid.NewGuid():N}.json");
        Assert.Equal(ThemeMode.Dark, new JsonSettingsStore(missing).Load().Theme);

        string corrupt = Path.Combine(Path.GetTempPath(), $"glass-corrupt-{Guid.NewGuid():N}.json");
        File.WriteAllText(corrupt, "{ broken json");
        try
        {
            AppSettings loaded = new JsonSettingsStore(corrupt).Load();
            Assert.Equal(ThemeMode.Dark, loaded.Theme);
            Assert.Equal(0.62, loaded.GlassOpacity);
        }
        finally
        {
            File.Delete(corrupt);
        }
    }
}
