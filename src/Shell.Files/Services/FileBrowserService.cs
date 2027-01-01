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
    private readonly Func<string, FileOperationResult> _recycle;

    public FileBrowserService(ShellIconService icons)
        : this(icons, SendToRecycleBinCore)
    {
    }

    internal FileBrowserService(ShellIconService icons, Func<string, FileOperationResult> recycle)
    {
        ArgumentNullException.ThrowIfNull(icons);
        ArgumentNullException.ThrowIfNull(recycle);
        _icons = icons;
        _recycle = recycle;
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
        if (string.IsNullOrEmpty(name))
        {
            return new FileOperationResult(false, "Invalid source path.");
        }

        string target = Path.Combine(destinationFolder, name);
        if (PrepareTarget(sourcePath, target, overwrite) is { } failure)
        {
            return failure;
        }

        if (Directory.Exists(sourcePath))
        {
            try
            {
                CopyDirectoryRecursive(sourcePath, target);
                return new FileOperationResult(true, $"Copied \"{name}\".", target);
            }
            catch (Exception ex)
            {
                string partialNote = Directory.Exists(target) ? " A partial copy may remain at the destination." : string.Empty;
                return new FileOperationResult(false, $"Copy failed: {ex.Message}{partialNote}");
            }
        }

        if (File.Exists(sourcePath))
        {
            try
            {
                File.Copy(sourcePath, target, overwrite: false);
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
        if (string.IsNullOrEmpty(name))
        {
            return new FileOperationResult(false, "Invalid source path.");
        }

        string target = Path.Combine(destinationFolder, name);
        if (PrepareTarget(sourcePath, target, overwrite) is { } failure)
        {
            return failure;
        }

        // Cross-volume moves cannot pass through the Recycle Bin; refuse rather than permanently delete the source.
        if (!FileOperationGuard.IsSameVolume(sourcePath, target) &&
            !FileOperationGuard.CanUseRecycleBin(sourcePath))
        {
            return new FileOperationResult(false,
                "Cannot move from a drive without a Recycle Bin (this would permanently delete the source).");
        }

        if (Directory.Exists(sourcePath))
        {
            try
            {
                Directory.Move(sourcePath, target);
                return new FileOperationResult(true, $"Moved \"{name}\".", target);
            }
            catch (Exception ex) when (Directory.Exists(sourcePath) && !Directory.Exists(target))
            {
                // Directory.Move only works within one volume: copy first, then recycle the source.
                try
                {
                    CopyDirectoryRecursive(sourcePath, target);
                    FileOperationResult recycled = SendToRecycleBin(sourcePath);
                    return recycled.Success
                        ? new FileOperationResult(true, $"Moved \"{name}\".", target)
                        : new FileOperationResult(false, $"Copied \"{name}\" but could not recycle source: {recycled.Message}");
                }
                catch (Exception copyEx)
                {
                    try { Directory.Delete(target, recursive: true); } catch { /* best-effort cleanup of partial copy */ }
                    return new FileOperationResult(false, $"Move failed: {ex.Message} (copy fallback: {copyEx.Message})");
                }
            }
            catch (Exception ex)
            {
                return new FileOperationResult(false, $"Move failed: {ex.Message}");
            }
        }

        if (File.Exists(sourcePath))
        {
            if (!FileOperationGuard.IsSameVolume(sourcePath, target))
            {
                try
                {
                    File.Copy(sourcePath, target, overwrite: false);
                    FileOperationResult recycled = SendToRecycleBin(sourcePath);
                    return recycled.Success
                        ? new FileOperationResult(true, $"Moved \"{name}\".", target)
                        : new FileOperationResult(false, $"Copied \"{name}\" but could not recycle source: {recycled.Message}");
                }
                catch (Exception ex)
                {
                    return new FileOperationResult(false, $"Move failed: {ex.Message}");
                }
            }

            try
            {
                File.Move(sourcePath, target, overwrite: false);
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
        if (!FileOperationGuard.CanUseRecycleBin(path))
        {
            return new FileOperationResult(false,
                "Recycle Bin is unavailable on removable or network drives; delete was blocked to prevent permanent loss.");
        }

        return _recycle(path);
    }

    private static FileOperationResult SendToRecycleBinCore(string path)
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

    private FileOperationResult? PrepareTarget(string source, string target, bool overwrite)
    {
        if (!File.Exists(source) && !Directory.Exists(source))
        {
            return new FileOperationResult(false, "Source item does not exist.");
        }

        if (FileOperationGuard.IsSubpathOrSame(target, source) ||
            FileOperationGuard.IsSubpathOrSame(source, target))
        {
            return new FileOperationResult(false, "Cannot paste an item over or into itself.");
        }

        if (!FileOperationGuard.WouldOverwrite(target))
        {
            return null;
        }

        if (!overwrite)
        {
            return new FileOperationResult(false, "Item already exists in destination.");
        }

        // Never overwrite via File.Copy/Move(..., true): recycle the existing target first.
        FileOperationResult recycled = SendToRecycleBin(target);
        return recycled.Success ? null : recycled;
    }

    private static void CopyDirectoryRecursive(string sourceDir, string targetDir)
    {
        if (new DirectoryInfo(sourceDir).LinkTarget is not null)
        {
            throw new IOException($"Folder links are not supported: {sourceDir}");
        }

        Directory.CreateDirectory(targetDir);

        foreach (string file in Directory.GetFiles(sourceDir))
        {
            File.Copy(file, Path.Combine(targetDir, Path.GetFileName(file)), overwrite: false);
        }

        foreach (string subDir in Directory.GetDirectories(sourceDir))
        {
            CopyDirectoryRecursive(subDir, Path.Combine(targetDir, Path.GetFileName(subDir)));
        }
    }
}
