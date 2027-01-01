using Shell.Core;
using Shell.Core.Models;
using Shell.Core.Services;
using Shell.Theme;
using Xunit;

namespace Shell.Tests;

public sealed class ReadabilityAndCrashLogTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(),
        "GlassDesktopUI_Day5Tests_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Theory]
    [InlineData(255, 255, 255)]
    [InlineData(0, 0, 0)]
    [InlineData(255, 255, 0)]
    [InlineData(255, 0, 255)]
    [InlineData(128, 128, 128)]
    public void ThemeManagerDerive_ExtremeWallpapers_MeetsWcagContrastInDarkAndLight(byte r, byte g, byte b)
    {
        var color = new Rgb(r, g, b);
        var palette = new WallpaperPalette(
            new[] { color, color, color, color, color },
            Accent: color,
            Dominant: color,
            SourcePath: "synthetic");

        foreach (ThemeMode mode in new[] { ThemeMode.Dark, ThemeMode.Light })
        {
            DerivedTokens tokens = ThemeManager.Derive(palette, mode, opacity: 0.55, blurEnabled: true);

            Assert.True(ColorMath.ContrastRatio(tokens.TextPrimary, tokens.EffectiveSurface) >= 4.5);
            Assert.True(ColorMath.ContrastRatio(tokens.TextSecondary, tokens.EffectiveSurface) >= 4.5);
            Assert.True(ColorMath.ContrastRatio(tokens.AccentText, tokens.Accent) >= 4.5);
        }
    }

    [Fact]
    public void CrashLogger_WritesLogFileWithExceptionDetails()
    {
        var logger = new CrashLogger(_tempDir);
        string? logPath = logger.WriteCrashLog("UnitTest", new InvalidOperationException("Boom!"));

        Assert.NotNull(logPath);
        Assert.True(File.Exists(logPath));
        string content = File.ReadAllText(logPath!);
        Assert.Contains("UnitTest", content);
        Assert.Contains("InvalidOperationException", content);
        Assert.Contains("Boom!", content);
    }

    [Fact]
    public void CrashLogger_PendingNoticeAndAcknowledge_WorksAcrossLaunches()
    {
        var logger = new CrashLogger(_tempDir);
        Assert.Null(logger.GetLatestPendingCrashLog());

        string? logPath = logger.WriteCrashLog("Startup", new Exception("Fatal"));
        Assert.Equal(logPath, logger.GetLatestPendingCrashLog());

        logger.AcknowledgePendingCrashLogs();
        Assert.Null(logger.GetLatestPendingCrashLog());
    }

    [Fact]
    public void CrashLogger_PrunesOldLogsBeyondRetentionCap()
    {
        var logger = new CrashLogger(_tempDir);
        for (int i = 0; i < CrashLogger.MaxRetainedFiles + 3; i++)
        {
            logger.WriteCrashLog($"Test{i}", new Exception($"Err {i}"));
            Thread.Sleep(5);
        }

        int count = Directory.GetFiles(_tempDir, "crash-*.log").Length;
        Assert.True(count <= CrashLogger.MaxRetainedFiles);
    }
}
