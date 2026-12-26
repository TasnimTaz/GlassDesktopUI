using System.Text.Json;
using Shell.Widgets.Interfaces;
using Shell.Widgets.Models;

namespace Shell.Widgets.Stores;

/// <summary>
/// Atomic JSON store for widget settings and layouts in %AppData%\GlassDesktopUI\widgets.json.
/// </summary>
public sealed class JsonWidgetLayoutStore : IWidgetLayoutStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public JsonWidgetLayoutStore(string? storePath = null)
    {
        StorePath = storePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GlassDesktopUI",
            "widgets.json");
    }

    public string StorePath { get; }

    public WidgetSettings Load()
    {
        try
        {
            if (!File.Exists(StorePath))
            {
                return WidgetSettings.CreateDefault();
            }

            string json = File.ReadAllText(StorePath);
            WidgetSettings? loaded = JsonSerializer.Deserialize<WidgetSettings>(json, SerializerOptions);
            if (loaded is null)
            {
                return WidgetSettings.CreateDefault();
            }

            loaded.GridSize = loaded.GridSize is 8 or 16 ? loaded.GridSize : WidgetSettings.DefaultGridSize;
            loaded.Enabled ??= new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            loaded.Layouts ??= new List<WidgetLayout>();
            return loaded;
        }
        catch (IOException) { return WidgetSettings.CreateDefault(); }
        catch (UnauthorizedAccessException) { return WidgetSettings.CreateDefault(); }
        catch (JsonException) { return WidgetSettings.CreateDefault(); }
    }

    public void Save(WidgetSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        string? directory = Path.GetDirectoryName(StorePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(settings, SerializerOptions);
        string tempPath = StorePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, StorePath, overwrite: true);
    }
}
