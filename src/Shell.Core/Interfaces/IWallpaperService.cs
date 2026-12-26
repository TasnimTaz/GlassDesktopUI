namespace Shell.Core.Interfaces;

public sealed class WallpaperChangedEventArgs(string path, bool isManual) : EventArgs
{
    public string Path { get; } = path;
    public bool IsManual { get; } = isManual;
}

public interface IWallpaperService
{
    string CurrentPath { get; }
    bool IsManual { get; }
    event EventHandler<WallpaperChangedEventArgs>? Changed;
    string? PickManualImage();
    void Refresh();
    void Dispose();
}
