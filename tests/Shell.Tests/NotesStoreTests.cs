using Shell.Widgets.Widgets.Notes;
using Xunit;

namespace Shell.Tests;

public sealed class NotesStoreTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(),
        "GlassDesktopUI_NotesTests_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void SaveAndLoad_RoundTripsText()
    {
        string path = Path.Combine(_tempDir, "notes.json");
        var store = new NotesStore(path);

        store.Save("Line 1\nLine 2");
        Assert.Equal("Line 1\nLine 2", store.Load());
    }

    [Fact]
    public void Load_CorruptFile_ReturnsEmptyString()
    {
        Directory.CreateDirectory(_tempDir);
        string path = Path.Combine(_tempDir, "notes.json");
        File.WriteAllText(path, "not valid json");

        var store = new NotesStore(path);
        Assert.Equal(string.Empty, store.Load());
        Assert.True(File.Exists(path + ".bak"));
        Assert.Equal("not valid json", File.ReadAllText(path + ".bak"));
    }
}
