namespace Shell.App.Services;

/// <summary>
/// Remembers whether the "still running in the tray" hint has been shown.
/// The flag lives in %AppData%\GlassDesktopUI so it survives restarts.
/// </summary>
public sealed class TrayNoticeService
{
    public TrayNoticeService(string? flagPath = null)
    {
        FlagPath = flagPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GlassDesktopUI",
            "tray-notice-shown.txt");
    }

    public string FlagPath { get; }

    public bool ShouldShow()
    {
        try
        {
            return !File.Exists(FlagPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void MarkShown()
    {
        try
        {
            string? directory = Path.GetDirectoryName(FlagPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(FlagPath, DateTime.UtcNow.ToString("O"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Never block closing the window because a flag could not be written.
        }
    }
}
