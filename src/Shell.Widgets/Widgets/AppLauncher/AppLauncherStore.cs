using System.Text.Json;

namespace Shell.Widgets.Widgets.AppLauncher;

public sealed record PinnedAppItem(string Name, string Target);

/// <summary>
/// Persists pinned launcher items in %AppData%\GlassDesktopUI\launcher.json.
/// </summary>
public sealed class AppLauncherStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public AppLauncherStore(string? storePath = null)
    {
        StorePath = storePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GlassDesktopUI",
            "launcher.json");
    }

    public string StorePath { get; }

    public static List<PinnedAppItem> CreateDefaultItems() => new()
    {
        new PinnedAppItem("Notepad", "notepad.exe"),
        new PinnedAppItem("Calculator", "calc.exe"),
        new PinnedAppItem("Explorer", "explorer.exe"),
        new PinnedAppItem("Display", "ms-settings:display"),
        new PinnedAppItem("Task Mgr", "taskmgr.exe")
    };

    public List<PinnedAppItem> Load()
    {
        try
        {
            if (!File.Exists(StorePath))
            {
                return CreateDefaultItems();
            }

            string json = File.ReadAllText(StorePath);
            List<PinnedAppItem>? items = JsonSerializer.Deserialize<List<PinnedAppItem>>(json, SerializerOptions);
            return items is { Count: > 0 } ? items : CreateDefaultItems();
        }
        catch (IOException) { return CreateDefaultItems(); }
        catch (UnauthorizedAccessException) { return CreateDefaultItems(); }
        catch (JsonException) { return CreateDefaultItems(); }
    }

    public void Save(IEnumerable<PinnedAppItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        string? directory = Path.GetDirectoryName(StorePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(items.ToList(), SerializerOptions);
        string tempPath = StorePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, StorePath, overwrite: true);
    }
}
