namespace Shell.Core.Models;

public sealed class AppSettings
{
    public ThemeMode Theme { get; set; } = ThemeMode.Dark;
    public string? ManualWallpaperPath { get; set; }
    public bool BlurEnabled { get; set; } = true;
    public double GlassOpacity { get; set; } = 0.62;
    public string? AccentOverrideHex { get; set; }
    public int AnimationSpeedMs { get; set; } = 120;
    public bool StartWithWindows { get; set; }
}
