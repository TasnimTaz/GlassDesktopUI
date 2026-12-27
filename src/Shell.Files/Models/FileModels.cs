using System.Windows.Media;

namespace Shell.Files.Models;

public sealed record FileEntry(
    string Name,
    string FullPath,
    bool IsDirectory,
    long SizeBytes,
    DateTime ModifiedLocal,
    string SizeText,
    string ModifiedText,
    ImageSource? Icon);

public sealed record DriveEntry(
    string Name,
    string RootPath,
    string DisplayText);

public sealed record QuickAccessItem(
    string Label,
    string FullPath);

public sealed record FileOperationResult(
    bool Success,
    string Message,
    string? ResultPath = null);
