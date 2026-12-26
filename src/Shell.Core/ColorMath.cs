using Shell.Core.Models;

namespace Shell.Core;

/// <summary>
/// WCAG contrast and HSV color helpers used by palette extraction and theme token generation.
/// </summary>
public static class ColorMath
{
    public const double MinimumContrastRatio = 4.5;

    private static readonly Rgb White = new(255, 255, 255);
    private static readonly Rgb Black = new(0, 0, 0);

    public static double RelativeLuminance(Rgb color)
    {
        static double Linearize(byte channel)
        {
            double s = channel / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Linearize(color.R))
             + (0.7152 * Linearize(color.G))
             + (0.0722 * Linearize(color.B));
    }

    public static double ContrastRatio(Rgb first, Rgb second)
    {
        double l1 = RelativeLuminance(first);
        double l2 = RelativeLuminance(second);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    /// <summary>
    /// Returns a color at least <paramref name="minRatio"/> against <paramref name="background"/>,
    /// shifting <paramref name="foreground"/> as little as possible toward white or black.
    /// </summary>
    public static Rgb EnsureContrast(Rgb foreground, Rgb background, double minRatio = MinimumContrastRatio)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minRatio);
        if (ContrastRatio(foreground, background) >= minRatio)
        {
            return foreground;
        }

        Rgb target = ContrastRatio(White, background) >= ContrastRatio(Black, background) ? White : Black;
        double low = 0.0;
        double high = 1.0;

        for (int i = 0; i < 20; i++)
        {
            double mid = (low + high) / 2.0;
            if (ContrastRatio(Blend(foreground, target, mid), background) >= minRatio)
            {
                high = mid;
            }
            else
            {
                low = mid;
            }
        }

        // Byte rounding can shave off a fraction of the ratio; nudge until the actual RGB meets it.
        for (int step = 0; step <= 50; step++)
        {
            Rgb candidate = Blend(foreground, target, Math.Min(1.0, high + step * 0.02));
            if (ContrastRatio(candidate, background) >= minRatio)
            {
                return candidate;
            }
        }

        return target;
    }

    public static Rgb Blend(Rgb first, Rgb second, double amount)
    {
        double t = Math.Clamp(amount, 0.0, 1.0);
        return new Rgb(
            (byte)Math.Round(first.R + (second.R - first.R) * t),
            (byte)Math.Round(first.G + (second.G - first.G) * t),
            (byte)Math.Round(first.B + (second.B - first.B) * t));
    }

    public static Rgb Composite(Rgb foreground, byte alpha, Rgb background)
    {
        double a = alpha / 255.0;
        return new Rgb(
            (byte)Math.Round(foreground.R * a + background.R * (1.0 - a)),
            (byte)Math.Round(foreground.G * a + background.G * (1.0 - a)),
            (byte)Math.Round(foreground.B * a + background.B * (1.0 - a)));
    }

    public static (double Hue, double Saturation, double Value) ToHsv(Rgb color)
    {
        double r = color.R / 255.0;
        double g = color.G / 255.0;
        double b = color.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;

        double hue = 0.0;
        if (delta > 0.0)
        {
            if (max == r) hue = 60.0 * (((g - b) / delta) % 6.0);
            else if (max == g) hue = 60.0 * (((b - r) / delta) + 2.0);
            else hue = 60.0 * (((r - g) / delta) + 4.0);
            if (hue < 0.0) hue += 360.0;
        }

        double saturation = max <= 0.0 ? 0.0 : delta / max;
        return (hue, saturation, max);
    }

    /// <summary>Vividness score in [0, 1]: HSV saturation weighted by value.</summary>
    public static double Vividness(Rgb color)
    {
        (_, double saturation, double value) = ToHsv(color);
        return saturation * value;
    }
}
