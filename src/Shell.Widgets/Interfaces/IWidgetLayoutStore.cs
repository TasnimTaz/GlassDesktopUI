using Shell.Widgets.Models;

namespace Shell.Widgets.Interfaces;

/// <summary>
/// Loads and persists widget settings and layouts to disk.
/// </summary>
public interface IWidgetLayoutStore
{
    string StorePath { get; }
    WidgetSettings Load();
    void Save(WidgetSettings settings);
}
