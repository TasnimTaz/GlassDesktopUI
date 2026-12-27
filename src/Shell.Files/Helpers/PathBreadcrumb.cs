namespace Shell.Files.Helpers;

public sealed record BreadcrumbSegment(string Label, string FullPath);

/// <summary>
/// Splits a filesystem path into clickable breadcrumb segments.
/// </summary>
public static class PathBreadcrumb
{
    public static IReadOnlyList<BreadcrumbSegment> Split(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return Array.Empty<BreadcrumbSegment>();
        }

        string normalized = Path.GetFullPath(path.Trim());
        string? root = Path.GetPathRoot(normalized);
        var segments = new List<BreadcrumbSegment>();

        if (!string.IsNullOrEmpty(root))
        {
            string rootLabel = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (string.IsNullOrEmpty(rootLabel))
            {
                rootLabel = root;
            }

            segments.Add(new BreadcrumbSegment(rootLabel, root));
            string rest = normalized[root.Length..];
            string current = root;

            foreach (string part in rest.Split(
                         new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                         StringSplitOptions.RemoveEmptyEntries))
            {
                current = Path.Combine(current, part);
                segments.Add(new BreadcrumbSegment(part, current));
            }
        }

        return segments;
    }
}
