using Shell.Core;
using Shell.Core.Models;
using Shell.Theme;
using Xunit;

namespace Shell.Tests;

public sealed class ContrastTests
{
    [Theory]
    [InlineData(255, 255, 255, 0, 0, 0, 21.0)]
    [InlineData(0, 0, 0, 0, 0, 0, 1.0)]
    [InlineData(255, 255, 255, 255, 255, 255, 1.0)]
    public void ContrastRatio_MatchesWcagReferenceValues(
        byte r1, byte g1, byte b1, byte r2, byte g2, byte b2, double expected)
    {
        double actual = ColorMath.ContrastRatio(new Rgb(r1, g1, b1), new Rgb(r2, g2, b2));
        Assert.Equal(expected, actual, precision: 2);
    }

    [Theory]
    [InlineData(128, 128, 128, 20, 24, 32)]
    [InlineData(255, 220, 30, 245, 247, 252)]
    [InlineData(40, 90, 200, 30, 34, 42)]
    [InlineData(120, 120, 120, 120, 120, 120)]
    public void EnsureContrast_ReachesAtLeast4Point5(
        byte fr, byte fg, byte fb, byte br, byte bg, byte bb)
    {
        var foreground = new Rgb(fr, fg, fb);
        var background = new Rgb(br, bg, bb);

        Rgb adjusted = ColorMath.EnsureContrast(foreground, background);

        Assert.True(
            ColorMath.ContrastRatio(adjusted, background) >= ColorMath.MinimumContrastRatio,
            $"Contrast {ColorMath.ContrastRatio(adjusted, background):0.00} for {adjusted.ToHex()} on {background.ToHex()}");
    }

    [Fact]
    public void EnsureContrast_KeepsAlreadyReadableColorUnchanged()
    {
        var foreground = new Rgb(255, 255, 255);
        var background = new Rgb(10, 20, 30);

        Assert.Equal(foreground, ColorMath.EnsureContrast(foreground, background));
    }

    [Fact]
    public void DerivedTokens_MaintainContrastForBothThemes()
    {
        var palette = new WallpaperPalette(
            new[] { new Rgb(230, 210, 40), new Rgb(120, 130, 140), new Rgb(40, 50, 60), new Rgb(200, 120, 60), new Rgb(90, 80, 120) },
            Accent: new Rgb(230, 210, 40),
            Dominant: new Rgb(120, 130, 140),
            SourcePath: "test.png");

        foreach (ThemeMode mode in new[] { ThemeMode.Dark, ThemeMode.Light })
        {
            DerivedTokens tokens = ThemeManager.Derive(palette, mode, opacity: 0.62, blurEnabled: true);

            Assert.True(ColorMath.ContrastRatio(tokens.Accent, tokens.EffectiveSurface) >= ColorMath.MinimumContrastRatio,
                $"{mode}: accent on glass surface");
            Assert.True(ColorMath.ContrastRatio(tokens.AccentText, tokens.Accent) >= ColorMath.MinimumContrastRatio,
                $"{mode}: text on accent");
            Assert.True(ColorMath.ContrastRatio(tokens.TextPrimary, tokens.EffectiveSurface) >= ColorMath.MinimumContrastRatio,
                $"{mode}: primary text on glass surface");
            Assert.True(ColorMath.ContrastRatio(tokens.TextSecondary, tokens.EffectiveSurface) >= ColorMath.MinimumContrastRatio,
                $"{mode}: secondary text on glass surface");
        }
    }
}
