using System.Text;

namespace Shell.Core.Services;

/// <summary>
/// Writes unhandled exception reports to %AppData%\GlassDesktopUI\logs\.
/// </summary>
public sealed class CrashLogger
{
    public CrashLogger(string? logsDirectory = null)
    {
        LogsDirectory = logsDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GlassDesktopUI",
            "logs");
    }

    public string LogsDirectory { get; }

    public string? WriteCrashLog(string source, Exception exception)
    {
        try
        {
            Directory.CreateDirectory(LogsDirectory);
            string fileName = $"crash-{DateTime.Now:yyyyMMdd-HHmmss-fff}.log";
            string path = Path.Combine(LogsDirectory, fileName);

            var sb = new StringBuilder();
            sb.AppendLine($"Timestamp: {DateTimeOffset.Now:O}");
            sb.AppendLine($"Source: {source}");
            sb.AppendLine($"OS: {Environment.OSVersion}");
            sb.AppendLine($"Runtime: {Environment.Version}");
            sb.AppendLine();
            sb.AppendLine(exception.ToString());

            File.WriteAllText(path, sb.ToString());
            return path;
        }
        catch
        {
            return null;
        }
    }
}
