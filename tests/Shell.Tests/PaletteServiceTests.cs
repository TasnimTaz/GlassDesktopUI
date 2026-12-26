using System.Windows.Media;
using System.Windows.Media.Imaging;
using Shell.Core;
using Shell.Core.Models;
using Shell.Core.Services;
using Xunit;

namespace Shell.Tests;

public sealed class PaletteServiceTests
{
    private readonly PaletteService _service = new();

    [Fact]
    public async Task ExtractAsync_MissingImage_ReturnsFallback()
    {
        string missing = Path.Combine(Path.GetTempPath(), $"glass-missing-{Guid.NewGuid():N}.png");

        WallpaperPalette palette = await _service.ExtractAsync(missing);

        Assert.True(palette.IsFallback);
        Assert.Equal(5, palette.Colors.Count);
    }

    [Fact]
    public async Task ExtractAsync_UnreadableImage_ReturnsFallback()
    {
        string path = Path.Combine(Path.GetTempPath(), $"glass-corrupt-{Guid.NewGuid():N}.png");
        await File.WriteAllBytesAsync(path, new byte[] { 1, 2, 3, 4, 5 });

        try
        {
            WallpaperPalette palette = await _service.ExtractAsync(path);
            Assert.True(palette.IsFallback);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ExtractAsync_SolidImage_ProducesMatchingAccent()
    {
        var color = new Rgb(235, 60, 45);
        string path = Path.Combine(Path.GetTempPath(), $"glass-solid-{Guid.NewGuid():N}.png");
        WriteSolidPng(path, color);

        try
        {
            WallpaperPalette palette = await _service.ExtractAsync(path);

            Assert.False(palette.IsFallback);
            Assert.Equal(5, palette.Colors.Count);
            Assert.True(ColorMath.Vividness(palette.Accent) > 0.7);
            Assert.InRange(Math.Abs(palette.Accent.R - color.R), 0, 6);
            Assert.InRange(Math.Abs(palette.Accent.G - color.G), 0, 6);
            Assert.InRange(Math.Abs(palette.Accent.B - color.B), 0, 6);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void WriteSolidPng(string path, Rgb color)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                int width = 200;
                int height = 140;
                var bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
                byte[] pixels = new byte[width * height * 4];
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    pixels[i] = color.B;
                    pixels[i + 1] = color.G;
                    pixels[i + 2] = color.R;
                    pixels[i + 3] = 255;
                }

                bitmap.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream = File.Create(path);
                encoder.Save(stream);
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            throw new InvalidOperationException("Failed to create test PNG.", failure);
        }
    }
}
