using System.Diagnostics;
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

    /// <summary>Raised whenever the pinned-app list is saved, so the dock can update immediately.</summary>
    public static event EventHandler? Changed;

    /// <summary>
    /// Starts a pinned app and reports a friendly error instead of swallowing failures.
    /// </summary>
    public static bool TryLaunch(string? target, out string? error)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            error = "No launch target was specified.";
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo(target.Trim()) { UseShellExecute = true });
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = $"Could not start \"{target.Trim()}\": {ex.Message}";
            return false;
        }
    }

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
        Changed?.Invoke(null, EventArgs.Empty);
    }
}
