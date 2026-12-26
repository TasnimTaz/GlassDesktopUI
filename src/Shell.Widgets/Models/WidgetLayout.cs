namespace Shell.Widgets.Models;

/// <summary>
/// Persisted position and size of a widget in monitor work-area-relative DIPs.
/// </summary>
public record WidgetLayout(
    string Id,
    double X,
    double Y,
    double W,
    double H,
    string Monitor);
