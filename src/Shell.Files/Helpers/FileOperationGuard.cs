namespace Shell.Files.Helpers;

/// <summary>
/// Pure validation and safety checks for file and folder operations.
/// </summary>
public static class FileOperationGuard
{
    public static bool IsValidEntryName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        string trimmed = name.Trim();
        if (trimmed is "." or "..")
        {
            return false;
        }

        char[] invalid = Path.GetInvalidFileNameChars();
        return trimmed.IndexOfAny(invalid) < 0;
    }

    public static bool WouldOverwrite(string destinationPath)
    {
        return File.Exists(destinationPath) || Directory.Exists(destinationPath);
    }

    public static bool IsSubpathOrSame(string sourceDir, string destinationDir)
    {
        string src = Path.GetFullPath(sourceDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string dst = Path.GetFullPath(destinationDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (string.Equals(src, dst, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return dst.StartsWith(src + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Only fixed local drives reliably support the Windows Recycle Bin.
    /// Removable/network drives usually delete permanently, so destructive operations are blocked there.
    /// </summary>
    public static bool CanUseRecycleBin(string path)
    {
        try
        {
            string? root = Path.GetPathRoot(Path.GetFullPath(path));
            if (string.IsNullOrWhiteSpace(root))
            {
                return false;
            }

            var drive = new DriveInfo(root);
            return drive.IsReady && drive.DriveType == DriveType.Fixed;
        }
        catch
        {
            return false;
        }
    }

    public static bool IsSameVolume(string pathA, string pathB)
    {
        string? rootA = Path.GetPathRoot(Path.GetFullPath(pathA));
        string? rootB = Path.GetPathRoot(Path.GetFullPath(pathB));
        return !string.IsNullOrWhiteSpace(rootA)
            && string.Equals(rootA, rootB, StringComparison.OrdinalIgnoreCase);
    }
}
