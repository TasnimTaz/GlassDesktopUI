using System.Windows;
using Microsoft.Win32;

namespace Shell.Widgets.Services;

public enum WallpaperFitStyle
{
    Fill,
    Fit,
    Stretch,
    Center,
    Tile,
    Span
}

public readonly record struct WallpaperCropResult(
    Rect NormalizedViewbox,
    bool IsTiled,
    double TileWidth,
    double TileHeight,
    double TileOffsetX,
    double TileOffsetY);

/// <summary>
/// Maps a widget's screen rectangle to the corresponding region of the desktop wallpaper
/// according to Windows WallpaperStyle and TileWallpaper settings.
/// </summary>
public static class WallpaperCropMapper
{
    public static WallpaperFitStyle ReadSystemWallpaperStyle()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", writable: false);
            string? style = key?.GetValue("WallpaperStyle")?.ToString();
            string? tile = key?.GetValue("TileWallpaper")?.ToString();
            return ParseStyle(style, tile);
        }
        catch
        {
            return WallpaperFitStyle.Fill;
        }
    }

    public static WallpaperFitStyle ParseStyle(string? wallpaperStyle, string? tileWallpaper)
    {
        if (string.Equals(tileWallpaper, "1", StringComparison.Ordinal))
        {
            return WallpaperFitStyle.Tile;
        }

        return wallpaperStyle switch
        {
            "10" => WallpaperFitStyle.Fill,
            "6" => WallpaperFitStyle.Fit,
            "2" => WallpaperFitStyle.Stretch,
            "0" => WallpaperFitStyle.Center,
            "22" => WallpaperFitStyle.Span,
            _ => WallpaperFitStyle.Fill
        };
    }

    public static WallpaperCropResult Map(
        Rect widgetRect,
        Rect monitorBounds,
        Rect virtualScreenBounds,
        Size imagePixelSize,
        WallpaperFitStyle style)
    {
        if (imagePixelSize.Width <= 0 || imagePixelSize.Height <= 0 ||
            monitorBounds.Width <= 0 || monitorBounds.Height <= 0)
        {
            return new WallpaperCropResult(new Rect(0, 0, 1, 1), false, 0, 0, 0, 0);
        }

        if (style == WallpaperFitStyle.Tile)
        {
            double relX = widgetRect.X - monitorBounds.X;
            double relY = widgetRect.Y - monitorBounds.Y;
            double offsetX = -(Mod(relX, imagePixelSize.Width));
            double offsetY = -(Mod(relY, imagePixelSize.Height));
            return new WallpaperCropResult(
                new Rect(0, 0, 1, 1),
                IsTiled: true,
                TileWidth: imagePixelSize.Width,
                TileHeight: imagePixelSize.Height,
                TileOffsetX: offsetX,
                TileOffsetY: offsetY);
        }

        Rect targetBounds = style == WallpaperFitStyle.Span &&
                            virtualScreenBounds.Width > 0 &&
                            virtualScreenBounds.Height > 0
            ? virtualScreenBounds
            : monitorBounds;

        Rect drawnImageRect = ComputeDrawnImageRect(targetBounds, imagePixelSize, style);
        if (drawnImageRect.Width <= 0 || drawnImageRect.Height <= 0)
        {
            return new WallpaperCropResult(new Rect(0, 0, 1, 1), false, 0, 0, 0, 0);
        }

        double u = (widgetRect.X - drawnImageRect.X) / drawnImageRect.Width;
        double v = (widgetRect.Y - drawnImageRect.Y) / drawnImageRect.Height;
        double uw = widgetRect.Width / drawnImageRect.Width;
        double vh = widgetRect.Height / drawnImageRect.Height;

        double clampedU = Math.Clamp(u, 0, 1);
        double clampedV = Math.Clamp(v, 0, 1);
        double clampedRight = Math.Clamp(u + uw, 0, 1);
        double clampedBottom = Math.Clamp(v + vh, 0, 1);

        double finalW = Math.Max(0.001, clampedRight - clampedU);
        double finalH = Math.Max(0.001, clampedBottom - clampedV);

        return new WallpaperCropResult(
            new Rect(clampedU, clampedV, finalW, finalH),
            IsTiled: false,
            TileWidth: 0,
            TileHeight: 0,
            TileOffsetX: 0,
            TileOffsetY: 0);
    }

    private static Rect ComputeDrawnImageRect(Rect target, Size imageSize, WallpaperFitStyle style)
    {
        switch (style)
        {
            case WallpaperFitStyle.Stretch:
                return target;

            case WallpaperFitStyle.Center:
            {
                double x = target.X + (target.Width - imageSize.Width) / 2.0;
                double y = target.Y + (target.Height - imageSize.Height) / 2.0;
                return new Rect(x, y, imageSize.Width, imageSize.Height);
            }

            case WallpaperFitStyle.Fit:
            {
                double scale = Math.Min(target.Width / imageSize.Width, target.Height / imageSize.Height);
                double w = imageSize.Width * scale;
                double h = imageSize.Height * scale;
                double x = target.X + (target.Width - w) / 2.0;
                double y = target.Y + (target.Height - h) / 2.0;
                return new Rect(x, y, w, h);
            }

            case WallpaperFitStyle.Fill:
            case WallpaperFitStyle.Span:
            default:
            {
                double scale = Math.Max(target.Width / imageSize.Width, target.Height / imageSize.Height);
                double w = imageSize.Width * scale;
                double h = imageSize.Height * scale;
                double x = target.X + (target.Width - w) / 2.0;
                double y = target.Y + (target.Height - h) / 2.0;
                return new Rect(x, y, w, h);
            }
        }
    }

    private static double Mod(double value, double modulus)
    {
        double r = value % modulus;
        return r < 0 ? r + modulus : r;
    }
}
