namespace Shell.Core.Models;

public sealed record WallpaperPalette(
    IReadOnlyList<Rgb> Colors,
    Rgb Accent,
    Rgb Dominant,
    string SourcePath,
    bool IsFallback = false)
{
    public static WallpaperPalette Fallback(string sourcePath = "") => new(
        new[]
        {
            new Rgb(96, 165, 250),
            new Rgb(129, 140, 248),
            new Rgb(45, 212, 191),
            new Rgb(148, 163, 184),
            new Rgb(30, 41, 59)
        },
        new Rgb(96, 165, 250),
        new Rgb(30, 41, 59),
        sourcePath,
        IsFallback: true);
}
