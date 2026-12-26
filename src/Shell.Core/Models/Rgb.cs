namespace Shell.Core.Models;

public readonly record struct Rgb(byte R, byte G, byte B)
{
    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";

    public static Rgb FromHex(string? hex, Rgb fallback = default)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return fallback;
        }

        string value = hex.Trim().TrimStart('#');
        if (value.Length != 6 || !byte.TryParse(value.AsSpan(0, 2), System.Globalization.NumberStyles.HexNumber, null, out byte r)
            || !byte.TryParse(value.AsSpan(2, 2), System.Globalization.NumberStyles.HexNumber, null, out byte g)
            || !byte.TryParse(value.AsSpan(4, 2), System.Globalization.NumberStyles.HexNumber, null, out byte b))
        {
            return fallback;
        }

        return new Rgb(r, g, b);
    }
}
