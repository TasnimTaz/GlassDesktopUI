namespace Shell.App.Services;

/// <summary>
/// Tracks whether the first-run welcome has been completed using a flag file
/// in %AppData%\GlassDesktopUI, so it is only shown once.
/// </summary>
public sealed class WelcomeService
{
    public WelcomeService(string? flagPath = null)
    {
        FlagPath = flagPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GlassDesktopUI",
            "welcome-completed.txt");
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

    public void MarkCompleted()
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
            // Never block startup because the flag could not be written.
        }
    }
}
