using System.Windows.Media;

namespace Shell.Monitor.Models;

/// <summary>
/// Bindable graph geometries and labels for a metric card.
/// </summary>
public sealed record MetricSeries(
    Geometry LineGeometry,
    Geometry FillGeometry,
    string ValueText,
    string SubText);
