using System.Text.Json;

namespace Shell.Widgets.Widgets.Notes;

public sealed record NotesDocument(string Text);

/// <summary>
/// Atomic JSON store for quick notes in %AppData%\GlassDesktopUI\notes.json.
/// </summary>
public sealed class NotesStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public NotesStore(string? storePath = null)
    {
        StorePath = storePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GlassDesktopUI",
            "notes.json");
    }

    public string StorePath { get; }

    public string Load()
    {
        try
        {
            if (!File.Exists(StorePath))
            {
                return string.Empty;
            }

            string json = File.ReadAllText(StorePath);
            NotesDocument? doc = JsonSerializer.Deserialize<NotesDocument>(json, SerializerOptions);
            return doc?.Text ?? string.Empty;
        }
        catch (IOException) { PreserveBackup(); return string.Empty; }
        catch (UnauthorizedAccessException) { PreserveBackup(); return string.Empty; }
        catch (JsonException) { PreserveBackup(); return string.Empty; }
    }

    private void PreserveBackup()
    {
        try
        {
            if (File.Exists(StorePath))
            {
                File.Copy(StorePath, StorePath + ".bak", overwrite: true);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public void Save(string text)
    {
        string? directory = Path.GetDirectoryName(StorePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(new NotesDocument(text ?? string.Empty), SerializerOptions);
        string tempPath = StorePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, StorePath, overwrite: true);
    }
}
