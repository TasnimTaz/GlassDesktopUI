using System.Windows.Media.Imaging;
using Shell.Core.Interfaces;
using Shell.Core.Models;

namespace Shell.Core.Services;

/// <summary>
/// Downscales a wallpaper to 100x100 off the UI thread and extracts a 5-color
/// palette with seeded k-means. Missing or unreadable images yield a fallback palette.
/// </summary>
public sealed class PaletteService : IPaletteService
{
    public const int SampleSize = 100;

    public async Task<WallpaperPalette> ExtractAsync(string imagePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            return WallpaperPalette.Fallback(imagePath ?? string.Empty);
        }

        try
        {
            Rgb[] pixels = await Task.Run(() => DecodeToSample(imagePath), cancellationToken)
                .ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            IReadOnlyList<ColorCluster> clusters = KMeans.Cluster(pixels, KMeans.DefaultClusters, KMeans.DefaultSeed);
            if (clusters.Count == 0)
            {
                return WallpaperPalette.Fallback(imagePath);
            }

            Rgb accent = clusters
                .OrderByDescending(c => ColorMath.Vividness(c.Center))
                .ThenByDescending(c => c.Count)
                .First()
                .Center;

            Rgb dominant = clusters
                .OrderByDescending(c => c.Count)
                .First()
                .Center;

            return new WallpaperPalette(
                clusters.Select(c => c.Center).ToArray(),
                accent,
                dominant,
                imagePath);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return WallpaperPalette.Fallback(imagePath);
        }
    }

    private static Rgb[] DecodeToSample(string path)
    {
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
        {
            return DecodeCore(path);
        }

        // WPF imaging requires an STA thread; run a dedicated one off the UI thread.
        var completion = new TaskCompletionSource<Rgb[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                completion.SetResult(DecodeCore(path));
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = "GlassPaletteDecode"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.GetAwaiter().GetResult();
    }

    private static Rgb[] DecodeCore(string path)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri(path, UriKind.Absolute);
        image.DecodePixelWidth = SampleSize;
        image.DecodePixelHeight = SampleSize;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
        image.EndInit();
        image.Freeze();

        var bitmap = new WriteableBitmap(image);
        int width = bitmap.PixelWidth;
        int height = bitmap.PixelHeight;
        int stride = width * 4;
        byte[] buffer = new byte[stride * height];
        bitmap.CopyPixels(buffer, stride, 0);

        // Center-crop to a square and resample to exactly 100x100 pixels.
        int square = Math.Min(width, height);
        int offsetX = (width - square) / 2;
        int offsetY = (height - square) / 2;
        var pixels = new Rgb[SampleSize * SampleSize];

        for (int y = 0; y < SampleSize; y++)
        {
            int sourceY = offsetY + (y * square / SampleSize);
            for (int x = 0; x < SampleSize; x++)
            {
                int sourceX = offsetX + (x * square / SampleSize);
                int index = (sourceY * stride) + (sourceX * 4);
                pixels[(y * SampleSize) + x] = new Rgb(buffer[index + 2], buffer[index + 1], buffer[index]);
            }
        }

        return pixels;
    }
}
