using Shell.Core.Models;

namespace Shell.Core.Interfaces;

public interface IPaletteService
{
    Task<WallpaperPalette> ExtractAsync(string imagePath, CancellationToken cancellationToken = default);
}
