using System.Text;

namespace Shell.Core.Services;

/// <summary>
/// Writes bounded unhandled exception reports to %AppData%\GlassDesktopUI\logs\
/// and detects unacknowledged crashes on the next launch.
/// </summary>
public sealed class CrashLogger
{
    public const int MaxLogCharacters = 64 * 1024;
    public const int MaxRetainedFiles = 10;
    private const string AckFileName = "last-ack.txt";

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
            PruneOldLogs();

            string fileName = $"crash-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.log";
            string path = Path.Combine(LogsDirectory, fileName);

            var sb = new StringBuilder();
            sb.AppendLine($"Timestamp: {DateTimeOffset.Now:O}");
            sb.AppendLine($"Source: {source}");
            sb.AppendLine($"OS: {Environment.OSVersion}");
            sb.AppendLine($"Runtime: {Environment.Version}");
            sb.AppendLine();
            sb.AppendLine(exception.ToString());

            string content = sb.ToString();
            if (content.Length > MaxLogCharacters)
            {
                content = content[..MaxLogCharacters] + Environment.NewLine + "[truncated]";
            }

            File.WriteAllText(path, content);
            return path;
        }
        catch
        {
            return null;
        }
    }

    public string? GetLatestPendingCrashLog()
    {
        try
        {
            if (!Directory.Exists(LogsDirectory))
            {
                return null;
            }

            DateTime ackUtc = DateTime.MinValue;
            string ackPath = Path.Combine(LogsDirectory, AckFileName);
            if (File.Exists(ackPath))
            {
                string raw = File.ReadAllText(ackPath).Trim();
                if (DateTimeOffset.TryParse(raw, out DateTimeOffset parsed))
                {
                    ackUtc = parsed.UtcDateTime;
                }
            }

            FileInfo? latest = new DirectoryInfo(LogsDirectory)
                .GetFiles("crash-*.log")
                .Where(f => f.LastWriteTimeUtc > ackUtc)
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .FirstOrDefault();

            return latest?.FullName;
        }
        catch
        {
            return null;
        }
    }

    public void AcknowledgePendingCrashLogs()
    {
        try
        {
            Directory.CreateDirectory(LogsDirectory);
            string ackPath = Path.Combine(LogsDirectory, AckFileName);
            File.WriteAllText(ackPath, DateTimeOffset.UtcNow.ToString("O"));
        }
        catch
        {
            // Ignore non-critical ack write failures.
        }
    }

    private void PruneOldLogs()
    {
        FileInfo[] logs = new DirectoryInfo(LogsDirectory)
            .GetFiles("crash-*.log")
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .ToArray();

        for (int i = MaxRetainedFiles - 1; i < logs.Length; i++)
        {
            try
            {
                logs[i].Delete();
            }
            catch
            {
                // Ignore locked files.
            }
        }
    }
}
