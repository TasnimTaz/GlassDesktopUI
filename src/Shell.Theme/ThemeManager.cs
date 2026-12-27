using System.Windows;
using System.Windows.Media;
using Shell.Core;
using Shell.Core.Models;
using ThemeMode = Shell.Core.Models.ThemeMode;

namespace Shell.Theme;

public sealed record DerivedTokens(
    Rgb Accent,
    Rgb AccentHover,
    Rgb AccentSubtle,
    Rgb AccentText,
    Rgb TextPrimary,
    Rgb TextSecondary,
    Rgb GlassSurface,
    Rgb EffectiveSurface,
    Rgb GlassFallback,
    Rgb CardSurface,
    Rgb ButtonSurface,
    Rgb HoverOverlay,
    Rgb GlassBorder,
    Rgb Track,
    Rgb Thumb,
    IReadOnlyList<Rgb> Swatches);

/// <summary>
/// Swaps Dark/Light token dictionaries and updates derived, contrast-safe tokens
/// in place so every DynamicResource consumer refreshes live.
/// </summary>
public sealed class ThemeManager
{
    private static readonly Rgb White = new(255, 255, 255);
    private static readonly Rgb Black = new(0, 0, 0);
    private static readonly Rgb DarkTint = new(18, 22, 30);
    private static readonly Rgb LightTint = new(246, 248, 252);

    private const string DurationsSource = "pack://application:,,,/Shell.Theme;component/Resources/Durations.xaml";
    private const string StylesSource = "pack://application:,,,/Shell.Theme;component/Resources/Styles.xaml";

    private readonly ResourceDictionary _dark = LoadTokens("Tokens.Dark.xaml");
    private readonly ResourceDictionary _light = LoadTokens("Tokens.Light.xaml");
    private ResourceDictionary? _active;
    private Duration? _lastHoverDuration;

    public ThemeMode Mode { get; private set; } = ThemeMode.Dark;

    public static DerivedTokens Derive(
        WallpaperPalette palette,
        ThemeMode mode,
        double opacity,
        bool blurEnabled,
        Rgb? accentOverride = null)
    {
        ArgumentNullException.ThrowIfNull(palette);

        Rgb rawAccent = accentOverride ?? palette.Accent;
        double effectiveOpacity = blurEnabled ? Math.Clamp(opacity, 0.55, 0.70) : 0.96;
        byte alpha = (byte)Math.Round(effectiveOpacity * 255);
        Rgb tint = mode == ThemeMode.Dark ? DarkTint : LightTint;
        Rgb effectiveSurface = ColorMath.Composite(tint, alpha, palette.Dominant);

        // Every foreground token is guaranteed >= 4.5:1 against its background.
        Rgb accent = ColorMath.EnsureContrast(rawAccent, effectiveSurface);
        Rgb accentForeground = ColorMath.ContrastRatio(White, accent) >= ColorMath.ContrastRatio(Black, accent)
            ? White
            : Black;
        Rgb accentText = ColorMath.EnsureContrast(accentForeground, accent);
        Rgb accentHover = ColorMath.EnsureContrast(
            ColorMath.Blend(accent, mode == ThemeMode.Dark ? White : Black, 0.18),
            effectiveSurface);

        Rgb textPrimary = ColorMath.EnsureContrast(mode == ThemeMode.Dark ? White : Black, effectiveSurface);
        Rgb textSecondaryBase = mode == ThemeMode.Dark ? new Rgb(196, 205, 223) : new Rgb(71, 85, 105);
        Rgb textSecondary = ColorMath.EnsureContrast(textSecondaryBase, effectiveSurface);

        Rgb glassFallback = ColorMath.Blend(tint, palette.Dominant, mode == ThemeMode.Dark ? 0.18 : 0.12);
        Rgb cardTint = mode == ThemeMode.Dark ? new Rgb(30, 38, 51) : White;
        Rgb buttonTint = mode == ThemeMode.Dark ? new Rgb(38, 48, 65) : White;

        return new DerivedTokens(
            Accent: accent,
            AccentHover: accentHover,
            AccentSubtle: accent,
            AccentText: accentText,
            TextPrimary: textPrimary,
            TextSecondary: textSecondary,
            GlassSurface: tint,
            EffectiveSurface: effectiveSurface,
            GlassFallback: glassFallback,
            CardSurface: cardTint,
            ButtonSurface: buttonTint,
            HoverOverlay: White,
            GlassBorder: White,
            Track: mode == ThemeMode.Dark ? White : Black,
            Thumb: accent,
            Swatches: palette.Colors);
    }

    public void Apply(WallpaperPalette palette, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(palette);
        ArgumentNullException.ThrowIfNull(settings);

        Application app = Application.Current
            ?? throw new InvalidOperationException("ThemeManager requires a running WPF Application.");

        ResourceDictionary target = settings.Theme == ThemeMode.Dark ? _dark : _light;
        ResourceDictionary inactive = ReferenceEquals(target, _dark) ? _light : _dark;
        var merged = app.Resources.MergedDictionaries;

        // Later merged dictionaries take precedence for DynamicResource lookup.
        if (!merged.Contains(inactive))
        {
            merged.Add(inactive);
        }

        if (!merged.Contains(target))
        {
            merged.Add(target);
        }
        else if (merged.IndexOf(target) != merged.Count - 1)
        {
            merged.Remove(target);
            merged.Add(target);
        }

        Mode = settings.Theme;
        _active = target;

        Rgb? accentOverride = Rgb.FromHex(settings.AccentOverrideHex, fallback: default);
        if (string.IsNullOrWhiteSpace(settings.AccentOverrideHex))
        {
            accentOverride = null;
        }

        DerivedTokens darkTokens = Derive(palette, ThemeMode.Dark, settings.GlassOpacity, settings.BlurEnabled, accentOverride);
        DerivedTokens lightTokens = Derive(palette, ThemeMode.Light, settings.GlassOpacity, settings.BlurEnabled, accentOverride);
        SetTokens(_dark, darkTokens, ThemeMode.Dark, settings);
        SetTokens(_light, lightTokens, ThemeMode.Light, settings);
        ApplyAnimationSpeed(merged, settings.AnimationSpeedMs);
    }

    private void ApplyAnimationSpeed(IList<ResourceDictionary> merged, int animationSpeedMs)
    {
        int hoverMs = Math.Clamp(animationSpeedMs, 40, 400);
        int panelMs = Math.Clamp((int)Math.Round(hoverMs * 1.83), 60, 720);
        var hoverDuration = new Duration(TimeSpan.FromMilliseconds(hoverMs));
        var panelDuration = new Duration(TimeSpan.FromMilliseconds(panelMs));

        int durationsIndex = FindDictionaryIndexBySource(merged, DurationsSource);
        if (durationsIndex >= 0)
        {
            merged[durationsIndex]["HoverDuration"] = hoverDuration;
            merged[durationsIndex]["PanelDuration"] = panelDuration;
        }

        // Storyboard timelines resolve their StaticResource Duration when Styles.xaml loads,
        // so reload the styles dictionary when the configured animation speed changes.
        if (_lastHoverDuration == hoverDuration)
        {
            return;
        }

        _lastHoverDuration = hoverDuration;
        int stylesIndex = FindDictionaryIndexBySource(merged, StylesSource);
        if (stylesIndex >= 0)
        {
            merged.RemoveAt(stylesIndex);
            merged.Insert(Math.Min(stylesIndex, merged.Count),
                new ResourceDictionary { Source = new Uri(StylesSource, UriKind.Absolute) });
        }
    }

    private static int FindDictionaryIndexBySource(IList<ResourceDictionary> dictionaries, string source)
    {
        for (int i = 0; i < dictionaries.Count; i++)
        {
            if (string.Equals(dictionaries[i].Source?.ToString(), source, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static ResourceDictionary LoadTokens(string fileName)
    {
        return new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/Shell.Theme;component/Resources/{fileName}", UriKind.Absolute)
        };
    }

    private static void SetTokens(ResourceDictionary dictionary, DerivedTokens tokens, ThemeMode mode, AppSettings settings)
    {
        byte surfaceAlpha = (byte)Math.Round((settings.BlurEnabled ? Math.Clamp(settings.GlassOpacity, 0.55, 0.70) : 0.96) * 255);
        byte layerAlpha = (byte)Math.Round((settings.BlurEnabled ? 0.66 : 0.94) * 255);

        dictionary["AccentBrush"] = Brush(tokens.Accent);
        dictionary["AccentHoverBrush"] = Brush(tokens.AccentHover);
        dictionary["AccentSubtleBrush"] = Brush(tokens.AccentSubtle, 70);
        dictionary["TextOnAccentBrush"] = Brush(tokens.AccentText);
        dictionary["TextPrimaryBrush"] = Brush(tokens.TextPrimary);
        dictionary["TextSecondaryBrush"] = Brush(tokens.TextSecondary);
        dictionary["GlassSurfaceBrush"] = Brush(tokens.GlassSurface, surfaceAlpha);
        dictionary["GlassFallbackBrush"] = Brush(tokens.GlassFallback);
        dictionary["CardSurfaceBrush"] = Brush(tokens.CardSurface, layerAlpha);
        dictionary["ButtonSurfaceBrush"] = Brush(tokens.ButtonSurface, (byte)Math.Round(layerAlpha * 0.92));
        dictionary["HoverOverlayBrush"] = Brush(tokens.HoverOverlay, 26);
        dictionary["GlassBorderBrush"] = Brush(tokens.GlassBorder, 31);
        dictionary["TrackBrush"] = Brush(tokens.Track, mode == ThemeMode.Dark ? (byte)85 : (byte)55);
        dictionary["ThumbBrush"] = Brush(tokens.Thumb);
        dictionary["Swatch1Brush"] = Brush(Swatch(tokens.Swatches, 0));
        dictionary["Swatch2Brush"] = Brush(Swatch(tokens.Swatches, 1));
        dictionary["Swatch3Brush"] = Brush(Swatch(tokens.Swatches, 2));
        dictionary["Swatch4Brush"] = Brush(Swatch(tokens.Swatches, 3));
        dictionary["Swatch5Brush"] = Brush(Swatch(tokens.Swatches, 4));
        dictionary["CardShadowColor"] = mode == ThemeMode.Dark ? Colors.Black : Color.FromRgb(15, 23, 42);
    }

    private static Rgb Swatch(IReadOnlyList<Rgb> swatches, int index)
    {
        return index < swatches.Count ? swatches[index] : WallpaperPalette.Fallback().Colors[index];
    }

    private static SolidColorBrush Brush(Rgb color, byte alpha = 255)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }
}
