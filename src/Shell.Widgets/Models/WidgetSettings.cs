namespace Shell.Widgets.Models;

/// <summary>
/// Persisted widget host configuration and per-widget layouts.
/// </summary>
public sealed class WidgetSettings
{
    public const double DefaultGridSize = 8;

    public bool Locked { get; set; }
    public bool EditMode { get; set; }
    public double GridSize { get; set; } = DefaultGridSize;
    public Dictionary<string, bool> Enabled { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<WidgetLayout> Layouts { get; set; } = new();

    public static WidgetSettings CreateDefault() => new()
    {
        Locked = false,
        EditMode = false,
        GridSize = DefaultGridSize,
        Enabled = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
        {
            ["clock"] = true,
            ["calendar"] = true,
            ["cpu-ram"] = true,
            ["notes"] = true,
            ["app-launcher"] = true
        },
        Layouts = new List<WidgetLayout>()
    };
}
