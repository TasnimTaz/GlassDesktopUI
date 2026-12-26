using System.Windows;

namespace Shell.Widgets.Interfaces;

/// <summary>
/// Contract for a desktop widget hosted in a borderless widget window.
/// </summary>
public interface IWidget
{
    string Id { get; }
    string Title { get; }
    FrameworkElement View { get; }
    TimeSpan? RefreshInterval { get; }
    Task RefreshAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Describes a registered widget type and its default dimensions.
/// </summary>
public sealed record WidgetDescriptor(
    string Id,
    string Title,
    double DefaultWidth,
    double DefaultHeight,
    Func<IWidget> Factory);
