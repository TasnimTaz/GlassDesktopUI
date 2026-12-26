using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Shell.Core.Interfaces;
using Shell.Core.Services;

namespace Shell.Widgets.Services;

/// <summary>
/// Downscales and blurs the active wallpaper once, caching the result and cropping
/// per-widget regions so inactive widget windows keep a frosted glass backdrop.
/// </summary>
public sealed class WallpaperBackdropService : IDisposable
{
    private const int MaxBackdropWidth = 960;
    private const int BlurRadius = 18;

    private readonly IWallpaperService _wallpaperService;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private BitmapSource? _cachedBlur;
    private Size _originalImageSize;
    private string? _cachedPath;
    private bool _disposed;

    public WallpaperBackdropService(IWallpaperService wallpaperService)
    {
        ArgumentNullException.ThrowIfNull(wallpaperService);
        _wallpaperService = wallpaperService;
        _wallpaperService.Changed += OnWallpaperChanged;
    }

    public event EventHandler? BackdropUpdated;

    public void Invalidate()
    {
        _cachedBlur = null;
        _cachedPath = null;
        BackdropUpdated?.Invoke(this, EventArgs.Empty);
    }

    public async Task EnsureLoadedAsync(CancellationToken cancellationToken = default)
    {
        string path = _wallpaperService.CurrentPath;
        if (_cachedBlur is not null && string.Equals(_cachedPath, path, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_cachedBlur is not null && string.Equals(_cachedPath, path, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            (BitmapSource? blurred, Size origSize) = await Task.Run(
                () => BuildBlurredBitmap(path),
                cancellationToken).ConfigureAwait(false);

            _cachedBlur = blurred;
            _originalImageSize = origSize;
            _cachedPath = path;
        }
        finally
        {
            _gate.Release();
        }

        BackdropUpdated?.Invoke(this, EventArgs.Empty);
    }

    public Brush? CreateBrushForWidget(Rect widgetBounds, Rect monitorBounds, Rect virtualScreenBounds)
    {
        if (_cachedBlur is null)
        {
            return null;
        }

        WallpaperFitStyle style = WallpaperCropMapper.ReadSystemWallpaperStyle();
        Size sourceSize = style == WallpaperFitStyle.Center || style == WallpaperFitStyle.Tile
            ? _originalImageSize
            : new Size(_cachedBlur.PixelWidth, _cachedBlur.PixelHeight);

        WallpaperCropResult crop = WallpaperCropMapper.Map(
            widgetBounds,
            monitorBounds,
            virtualScreenBounds,
            sourceSize,
            style);

        if (crop.IsTiled)
        {
            var tileBrush = new ImageBrush(_cachedBlur)
            {
                Stretch = Stretch.Fill,
                TileMode = TileMode.Tile,
                ViewportUnits = BrushMappingMode.Absolute,
                Viewport = new Rect(crop.TileOffsetX, crop.TileOffsetY, crop.TileWidth, crop.TileHeight)
            };
            tileBrush.Freeze();
            return tileBrush;
        }

        var brush = new ImageBrush(_cachedBlur)
        {
            Stretch = Stretch.Fill,
            ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
            Viewbox = crop.NormalizedViewbox
        };
        brush.Freeze();
        return brush;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _wallpaperService.Changed -= OnWallpaperChanged;
        _gate.Dispose();
    }

    private void OnWallpaperChanged(object? sender, WallpaperChangedEventArgs e)
    {
        _cachedBlur = null;
        _cachedPath = null;
        _ = EnsureLoadedAsync();
    }

    private static (BitmapSource? Blurred, Size OriginalSize) BuildBlurredBitmap(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return (null, Size.Empty);
        }

        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
        {
            return DecodeAndBlurCore(path);
        }

        var tcs = new TaskCompletionSource<(BitmapSource?, Size)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                tcs.SetResult(DecodeAndBlurCore(path));
            }
            catch
            {
                tcs.SetResult((null, Size.Empty));
            }
        })
        {
            IsBackground = true,
            Name = "WidgetBackdropBlur"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return tcs.Task.GetAwaiter().GetResult();
    }

    private static (BitmapSource? Blurred, Size OriginalSize) DecodeAndBlurCore(string path)
    {
        var probe = new BitmapImage();
        probe.BeginInit();
        probe.UriSource = new Uri(path, UriKind.Absolute);
        probe.CacheOption = BitmapCacheOption.OnDemand;
        probe.CreateOptions = BitmapCreateOptions.IgnoreImageCache | BitmapCreateOptions.DelayCreation;
        probe.EndInit();
        var originalSize = new Size(probe.PixelWidth, probe.PixelHeight);

        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri(path, UriKind.Absolute);
        image.DecodePixelWidth = MaxBackdropWidth;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
        image.EndInit();
        image.Freeze();

        var converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        int width = converted.PixelWidth;
        int height = converted.PixelHeight;
        int stride = width * 4;
        byte[] src = new byte[stride * height];
        converted.CopyPixels(src, stride, 0);

        byte[] dst = new byte[src.Length];
        // Two fast box-blur passes produce a smooth frosted-glass appearance.
        BoxBlurHorizontal(src, dst, width, height, BlurRadius);
        BoxBlurVertical(dst, src, width, height, BlurRadius);
        BoxBlurHorizontal(src, dst, width, height, BlurRadius);
        BoxBlurVertical(dst, src, width, height, BlurRadius);

        BitmapSource result = BitmapSource.Create(
            width,
            height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            src,
            stride);
        result.Freeze();
        return (result, originalSize);
    }

    private static void BoxBlurHorizontal(byte[] src, byte[] dst, int width, int height, int radius)
    {
        int window = radius * 2 + 1;
        for (int y = 0; y < height; y++)
        {
            int row = y * width * 4;
            int sumB = 0, sumG = 0, sumR = 0, sumA = 0;

            for (int i = -radius; i <= radius; i++)
            {
                int x = Math.Clamp(i, 0, width - 1);
                int idx = row + x * 4;
                sumB += src[idx];
                sumG += src[idx + 1];
                sumR += src[idx + 2];
                sumA += src[idx + 3];
            }

            for (int x = 0; x < width; x++)
            {
                int outIdx = row + x * 4;
                dst[outIdx] = (byte)(sumB / window);
                dst[outIdx + 1] = (byte)(sumG / window);
                dst[outIdx + 2] = (byte)(sumR / window);
                dst[outIdx + 3] = (byte)(sumA / window);

                int removeX = Math.Clamp(x - radius, 0, width - 1);
                int addX = Math.Clamp(x + radius + 1, 0, width - 1);
                int removeIdx = row + removeX * 4;
                int addIdx = row + addX * 4;

                sumB += src[addIdx] - src[removeIdx];
                sumG += src[addIdx + 1] - src[removeIdx + 1];
                sumR += src[addIdx + 2] - src[removeIdx + 2];
                sumA += src[addIdx + 3] - src[removeIdx + 3];
            }
        }
    }

    private static void BoxBlurVertical(byte[] src, byte[] dst, int width, int height, int radius)
    {
        int window = radius * 2 + 1;
        int stride = width * 4;

        for (int x = 0; x < width; x++)
        {
            int col = x * 4;
            int sumB = 0, sumG = 0, sumR = 0, sumA = 0;

            for (int i = -radius; i <= radius; i++)
            {
                int y = Math.Clamp(i, 0, height - 1);
                int idx = y * stride + col;
                sumB += src[idx];
                sumG += src[idx + 1];
                sumR += src[idx + 2];
                sumA += src[idx + 3];
            }

            for (int y = 0; y < height; y++)
            {
                int outIdx = y * stride + col;
                dst[outIdx] = (byte)(sumB / window);
                dst[outIdx + 1] = (byte)(sumG / window);
                dst[outIdx + 2] = (byte)(sumR / window);
                dst[outIdx + 3] = (byte)(sumA / window);

                int removeY = Math.Clamp(y - radius, 0, height - 1);
                int addY = Math.Clamp(y + radius + 1, 0, height - 1);
                int removeIdx = removeY * stride + col;
                int addIdx = addY * stride + col;

                sumB += src[addIdx] - src[removeIdx];
                sumG += src[addIdx + 1] - src[removeIdx + 1];
                sumR += src[addIdx + 2] - src[removeIdx + 2];
                sumA += src[addIdx + 3] - src[removeIdx + 3];
            }
        }
    }
}
