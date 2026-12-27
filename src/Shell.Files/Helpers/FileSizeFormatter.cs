namespace Shell.Files.Helpers;

public static class FileSizeFormatter
{
    public static string Format(long bytes, bool isDirectory)
    {
        if (isDirectory)
        {
            return "—";
        }

        if (bytes < 0)
        {
            bytes = 0;
        }

        const double kb = 1024.0;
        const double mb = kb * 1024.0;
        const double gb = mb * 1024.0;

        return bytes switch
        {
            >= (long)gb => $"{bytes / gb:0.0} GB",
            >= (long)mb => $"{bytes / mb:0.0} MB",
            >= (long)kb => $"{bytes / kb:0} KB",
            _ => $"{bytes} B"
        };
    }
}
