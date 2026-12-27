using Microsoft.VisualBasic.FileIO;
using Shell.Files.Helpers;
using Shell.Files.Models;

namespace Shell.Files.Services;

/// <summary>
/// Async file enumeration and safe file operations (Recycle Bin only, overwrite-guarded).
/// </summary>
public sealed class FileBrowserService
{
    private readonly ShellIconService _icons;

    public FileBrowserService(ShellIconService icons)
    {
        ArgumentNullException.ThrowIfNull(icons);
        _icons = icons;
    }

    public IReadOnlyList<DriveEntry> GetDrives()
    {
        var list = new List<DriveEntry>();
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady)
                {
                    continue;
                }

                string label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? "Local Disk" : drive.VolumeLabel;
                string free = FileSizeFormatter.Format(drive.AvailableFreeSpace, isDirectory: false);
                list.Add(new DriveEntry(drive.Name, drive.RootDirectory.FullName, $"{drive.Name.TrimEnd('\\')} ({label}) · {free} free"));
            }
            catch
            {
                // Skip unavailable drives.
            }
        }

        return list;
    }

    public IReadOnlyList<QuickAccessItem> GetQuickAccess()
    {
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var items = new List<QuickAccessItem>
        {
            new("Home", userProfile),
            new("Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)),
            new("Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
            new("Downloads", Path.Combine(userProfile, "Downloads")),
            new("Pictures", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures))
        };

        return items.Where(i => !string.IsNullOrWhiteSpace(i.FullPath) && Directory.Exists(i.FullPath)).ToList();
    }

    public Task<IReadOnlyList<FileEntry>> EnumerateAsync(
        string folderPath,
        string? searchQuery = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<FileEntry>>(() =>
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            {
                return Array.Empty<FileEntry>();
            }

            var options = new EnumerationOptions
            {
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.System
            };

            string? query = string.IsNullOrWhiteSpace(searchQuery) ? null : searchQuery.Trim();
            var dirs = new List<FileEntry>();
            var files = new List<FileEntry>();
            var dirInfo = new DirectoryInfo(folderPath);

            foreach (DirectoryInfo sub in dirInfo.EnumerateDirectories("*", options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (query is not null && !sub.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                dirs.Add(new FileEntry(
                    sub.Name,
                    sub.FullName,
                    IsDirectory: true,
                    SizeBytes: 0,
                    ModifiedLocal: sub.LastWriteTime,
                    SizeText: FileSizeFormatter.Format(0, isDirectory: true),
                    ModifiedText: sub.LastWriteTime.ToString("yyyy-MM-dd HH:mm"),
                    Icon: _icons.GetIcon(sub.FullName, isDirectory: true)));
            }

            foreach (FileInfo file in dirInfo.EnumerateFiles("*", options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (query is not null && !file.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                files.Add(new FileEntry(
                    file.Name,
                    file.FullName,
                    IsDirectory: false,
                    SizeBytes: file.Length,
                    ModifiedLocal: file.LastWriteTime,
                    SizeText: FileSizeFormatter.Format(file.Length, isDirectory: false),
                    ModifiedText: file.LastWriteTime.ToString("yyyy-MM-dd HH:mm"),
                    Icon: _icons.GetIcon(file.FullName, isDirectory: false)));
            }

            dirs.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
            files.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
            dirs.AddRange(files);
            return dirs;
        }, cancellationToken);
    }

    public FileOperationResult CreateFolder(string parentPath, string folderName)
    {
        if (!FileOperationGuard.IsValidEntryName(folderName))
        {
            return new FileOperationResult(false, "Invalid folder name.");
        }

        string target = Path.Combine(parentPath, folderName.Trim());
        if (FileOperationGuard.WouldOverwrite(target))
        {
            return new FileOperationResult(false, $"\"{folderName}\" already exists.");
        }

        try
        {
            Directory.CreateDirectory(target);
            return new FileOperationResult(true, $"Created folder \"{folderName}\".", target);
        }
        catch (Exception ex)
        {
            return new FileOperationResult(false, $"Could not create folder: {ex.Message}");
        }
    }

    public FileOperationResult Rename(string sourcePath, string newName)
    {
        if (!FileOperationGuard.IsValidEntryName(newName))
        {
            return new FileOperationResult(false, "Invalid name.");
        }

        string? parent = Path.GetDirectoryName(sourcePath);
        if (string.IsNullOrEmpty(parent))
        {
            return new FileOperationResult(false, "Cannot rename root path.");
        }

        string target = Path.Combine(parent, newName.Trim());
        if (string.Equals(sourcePath, target, StringComparison.OrdinalIgnoreCase))
        {
            return new FileOperationResult(true, "Name unchanged.", target);
        }

        if (FileOperationGuard.WouldOverwrite(target))
        {
            return new FileOperationResult(false, $"\"{newName}\" already exists.");
        }

        try
        {
            if (Directory.Exists(sourcePath))
            {
                Directory.Move(sourcePath, target);
            }
            else if (File.Exists(sourcePath))
            {
                File.Move(sourcePath, target);
            }
            else
            {
                return new FileOperationResult(false, "Item no longer exists.");
            }

            return new FileOperationResult(true, $"Renamed to \"{newName}\".", target);
        }
        catch (Exception ex)
        {
            return new FileOperationResult(false, $"Rename failed: {ex.Message}");
        }
    }

    public FileOperationResult Copy(string sourcePath, string destinationFolder, bool overwrite)
    {
        string name = Path.GetFileName(sourcePath);
        string target = Path.Combine(destinationFolder, name);

        if (Directory.Exists(sourcePath))
        {
            if (FileOperationGuard.IsSubpathOrSame(sourcePath, destinationFolder))
            {
                return new FileOperationResult(false, "Cannot copy a folder into itself.");
            }

            if (!overwrite && FileOperationGuard.WouldOverwrite(target))
            {
                return new FileOperationResult(false, $"\"{name}\" already exists in destination.");
            }

            try
            {
                CopyDirectoryRecursive(sourcePath, target, overwrite);
                return new FileOperationResult(true, $"Copied \"{name}\".", target);
            }
            catch (Exception ex)
            {
                return new FileOperationResult(false, $"Copy failed: {ex.Message}");
            }
        }

        if (File.Exists(sourcePath))
        {
            if (!overwrite && FileOperationGuard.WouldOverwrite(target))
            {
                return new FileOperationResult(false, $"\"{name}\" already exists in destination.");
            }

            try
            {
                File.Copy(sourcePath, target, overwrite);
                return new FileOperationResult(true, $"Copied \"{name}\".", target);
            }
            catch (Exception ex)
            {
                return new FileOperationResult(false, $"Copy failed: {ex.Message}");
            }
        }

        return new FileOperationResult(false, "Source item does not exist.");
    }

    public FileOperationResult Move(string sourcePath, string destinationFolder, bool overwrite)
    {
        string name = Path.GetFileName(sourcePath);
        string target = Path.Combine(destinationFolder, name);

        if (Directory.Exists(sourcePath))
        {
            if (FileOperationGuard.IsSubpathOrSame(sourcePath, destinationFolder))
            {
                return new FileOperationResult(false, "Cannot move a folder into itself.");
            }

            if (FileOperationGuard.WouldOverwrite(target))
            {
                if (!overwrite)
                {
                    return new FileOperationResult(false, $"\"{name}\" already exists in destination.");
                }

                // Recycle existing target before moving when user confirmed overwrite.
                FileSystem.DeleteDirectory(target, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            }

            try
            {
                Directory.Move(sourcePath, target);
                return new FileOperationResult(true, $"Moved \"{name}\".", target);
            }
            catch (Exception ex)
            {
                return new FileOperationResult(false, $"Move failed: {ex.Message}");
            }
        }

        if (File.Exists(sourcePath))
        {
            if (FileOperationGuard.WouldOverwrite(target) && !overwrite)
            {
                return new FileOperationResult(false, $"\"{name}\" already exists in destination.");
            }

            try
            {
                File.Move(sourcePath, target, overwrite);
                return new FileOperationResult(true, $"Moved \"{name}\".", target);
            }
            catch (Exception ex)
            {
                return new FileOperationResult(false, $"Move failed: {ex.Message}");
            }
        }

        return new FileOperationResult(false, "Source item does not exist.");
    }

    public FileOperationResult SendToRecycleBin(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                return new FileOperationResult(true, $"Moved \"{Path.GetFileName(path)}\" to Recycle Bin.");
            }

            if (File.Exists(path))
            {
                FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                return new FileOperationResult(true, $"Moved \"{Path.GetFileName(path)}\" to Recycle Bin.");
            }

            return new FileOperationResult(false, "Item does not exist.");
        }
        catch (Exception ex)
        {
            return new FileOperationResult(false, $"Delete failed: {ex.Message}");
        }
    }

    private static void CopyDirectoryRecursive(string sourceDir, string targetDir, bool overwrite)
    {
        Directory.CreateDirectory(targetDir);

        foreach (string file in Directory.GetFiles(sourceDir))
        {
            string dest = Path.Combine(targetDir, Path.GetFileName(file));
            File.Copy(file, dest, overwrite);
        }

        foreach (string subDir in Directory.GetDirectories(sourceDir))
        {
            string destSub = Path.Combine(targetDir, Path.GetFileName(subDir));
            CopyDirectoryRecursive(subDir, destSub, overwrite);
        }
    }
}
