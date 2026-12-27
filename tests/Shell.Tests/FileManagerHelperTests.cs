using Shell.Files.Helpers;
using Shell.Files.Models;
using Shell.Files.Services;
using Xunit;

namespace Shell.Tests;

public sealed class FileManagerHelperTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(),
        "GlassDesktopUI_FilesTests_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void PathBreadcrumb_SplitsWindowsPathIntoSegments()
    {
        IReadOnlyList<BreadcrumbSegment> segments = PathBreadcrumb.Split(@"C:\Users\Test\Documents");

        Assert.Equal(4, segments.Count);
        Assert.Equal("C:", segments[0].Label);
        Assert.Equal(@"C:\", segments[0].FullPath);
        Assert.Equal("Documents", segments[3].Label);
        Assert.Equal(@"C:\Users\Test\Documents", segments[3].FullPath);
    }

    [Theory]
    [InlineData(0, true, "—")]
    [InlineData(500, false, "500 B")]
    [InlineData(4096, false, "4 KB")]
    [InlineData(2 * 1024 * 1024, false, "2.0 MB")]
    public void FileSizeFormatter_FormatsDirectoriesAndFiles(long bytes, bool isDir, string expected)
    {
        Assert.Equal(expected, FileSizeFormatter.Format(bytes, isDir));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("..", false)]
    [InlineData("bad|name", false)]
    [InlineData("valid_folder", true)]
    public void FileOperationGuard_ValidatesNames(string name, bool expected)
    {
        Assert.Equal(expected, FileOperationGuard.IsValidEntryName(name));
    }

    [Fact]
    public void FileOperationGuard_DetectsSubpath()
    {
        Assert.True(FileOperationGuard.IsSubpathOrSame(@"C:\Work\Folder", @"C:\Work\Folder\Sub"));
        Assert.True(FileOperationGuard.IsSubpathOrSame(@"C:\Work\Folder", @"C:\Work\Folder"));
        Assert.False(FileOperationGuard.IsSubpathOrSame(@"C:\Work\Folder", @"C:\Work\Other"));
    }

    [Fact]
    public async Task FileBrowserService_CreateRenameCopyMoveAndEnumerate_WorksInTempFolder()
    {
        Directory.CreateDirectory(_tempDir);
        var service = new FileBrowserService(new ShellIconService());

        FileOperationResult created = service.CreateFolder(_tempDir, "Alpha");
        Assert.True(created.Success);

        string filePath = Path.Combine(_tempDir, "hello.txt");
        await File.WriteAllTextAsync(filePath, "hello");

        FileOperationResult renamed = service.Rename(filePath, "world.txt");
        Assert.True(renamed.Success);
        Assert.True(File.Exists(Path.Combine(_tempDir, "world.txt")));

        string alphaDir = Path.Combine(_tempDir, "Alpha");
        FileOperationResult copied = service.Copy(Path.Combine(_tempDir, "world.txt"), alphaDir, overwrite: false);
        Assert.True(copied.Success);
        Assert.True(File.Exists(Path.Combine(alphaDir, "world.txt")));

        IReadOnlyList<FileEntry> entries = await service.EnumerateAsync(_tempDir);
        Assert.Equal(2, entries.Count);
        Assert.True(entries[0].IsDirectory);
        Assert.Equal("Alpha", entries[0].Name);
    }

    [Fact]
    public void Move_SameFolderOverwrite_RejectsWithoutRecyclingSource()
    {
        Directory.CreateDirectory(_tempDir);
        var recycled = new List<string>();
        var service = new FileBrowserService(new ShellIconService(), path =>
        {
            recycled.Add(path);
            return new FileOperationResult(true, "Recycled");
        });

        string folder = Path.Combine(_tempDir, "Payload");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "data.txt"), "important");

        FileOperationResult result = service.Move(folder, _tempDir, overwrite: true);

        Assert.False(result.Success);
        Assert.Contains("itself", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(recycled);
        Assert.True(File.Exists(Path.Combine(folder, "data.txt")));
        Assert.Equal("important", File.ReadAllText(Path.Combine(folder, "data.txt")));
    }

    [Fact]
    public void Copy_Overwrite_RecyclesExistingTargetFirst()
    {
        Directory.CreateDirectory(_tempDir);
        string recycleBin = Path.Combine(_tempDir, "RecycledHold");
        Directory.CreateDirectory(recycleBin);
        var service = new FileBrowserService(new ShellIconService(), path =>
        {
            string held = Path.Combine(recycleBin, Path.GetFileName(path));
            if (Directory.Exists(path)) Directory.Move(path, held);
            else if (File.Exists(path)) File.Move(path, held);
            return new FileOperationResult(true, "Recycled");
        });

        string sourceDir = Path.Combine(_tempDir, "Source");
        string destDir = Path.Combine(_tempDir, "Dest");
        Directory.CreateDirectory(sourceDir);
        Directory.CreateDirectory(destDir);
        Directory.CreateDirectory(Path.Combine(sourceDir, "Bundle"));
        Directory.CreateDirectory(Path.Combine(destDir, "Bundle"));
        File.WriteAllText(Path.Combine(sourceDir, "Bundle", "new.txt"), "new");
        File.WriteAllText(Path.Combine(destDir, "Bundle", "old.txt"), "old");

        FileOperationResult result = service.Copy(Path.Combine(sourceDir, "Bundle"), destDir, overwrite: true);

        Assert.True(result.Success);
        Assert.True(File.Exists(Path.Combine(destDir, "Bundle", "new.txt")));
        Assert.False(File.Exists(Path.Combine(destDir, "Bundle", "old.txt")));
        Assert.True(File.Exists(Path.Combine(recycleBin, "Bundle", "old.txt")));
        Assert.Equal("old", File.ReadAllText(Path.Combine(recycleBin, "Bundle", "old.txt")));
    }

    [Fact]
    public void Move_Overwrite_WhenRecycleFails_KeepsSourceAndTarget()
    {
        Directory.CreateDirectory(_tempDir);
        var service = new FileBrowserService(new ShellIconService(), _ =>
            new FileOperationResult(false, "Recycle Bin unavailable"));

        string sourceDir = Path.Combine(_tempDir, "Incoming");
        string destDir = Path.Combine(_tempDir, "Existing");
        Directory.CreateDirectory(sourceDir);
        Directory.CreateDirectory(destDir);
        File.WriteAllText(Path.Combine(sourceDir, "item.txt"), "incoming");
        File.WriteAllText(Path.Combine(destDir, "item.txt"), "existing");

        FileOperationResult result = service.Move(Path.Combine(sourceDir, "item.txt"), destDir, overwrite: true);

        Assert.False(result.Success);
        Assert.Equal("incoming", File.ReadAllText(Path.Combine(sourceDir, "item.txt")));
        Assert.Equal("existing", File.ReadAllText(Path.Combine(destDir, "item.txt")));
    }

    [Fact]
    public void Move_FolderCopyFallback_RecyclesSourceOnlyAfterCopySucceeds()
    {
        Directory.CreateDirectory(_tempDir);
        var recycled = new List<string>();
        var service = new FileBrowserService(new ShellIconService(), path =>
        {
            recycled.Add(path);
            Directory.Delete(path, recursive: true);
            return new FileOperationResult(true, "Recycled");
        });

        string source = Path.Combine(_tempDir, "CrossVolume");
        Directory.CreateDirectory(Path.Combine(source, "nested"));
        File.WriteAllText(Path.Combine(source, "nested", "keep.txt"), "keep");
        string missingParent = Path.Combine(_tempDir, "NotYetCreated", "Target");

        // Directory.Move fails when the parent is missing; the copy+recycle fallback must recover.
        FileOperationResult result = service.Move(source, missingParent, overwrite: false);

        Assert.True(result.Success);
        Assert.Equal("keep", File.ReadAllText(Path.Combine(missingParent, "CrossVolume", "nested", "keep.txt")));
        Assert.False(Directory.Exists(source));
        Assert.Equal(new[] { source }, recycled);
    }

    [Fact]
    public void CanUseRecycleBin_TrueForLocalFixedDrive()
    {
        Assert.True(FileOperationGuard.CanUseRecycleBin(_tempDir));
        Assert.True(FileOperationGuard.IsSameVolume(_tempDir, Path.Combine(_tempDir, "x")));
    }
}
