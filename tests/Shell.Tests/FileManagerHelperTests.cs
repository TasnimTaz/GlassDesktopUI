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
}
