using System.Text.Json;
using Shell.Widgets.Models;
using Shell.Widgets.Windows;

namespace Shell.Widgets.Services;

public sealed record LayoutImportResult(bool Success, WidgetSettings? Settings, string Message);

/// <summary>
/// Exports and imports widget layouts/settings as JSON with monitor work-area validation.
/// </summary>
public static class WidgetLayoutImportExportService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static void ExportToFile(string filePath, WidgetSettings settings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(settings);

        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string json = JsonSerializer.Serialize(settings, SerializerOptions);
        File.WriteAllText(filePath, json);
    }

    public static LayoutImportResult ImportFromFile(
        string filePath,
        IReadOnlyList<MonitorInfoModel>? monitors = null)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return new LayoutImportResult(false, null, "Selected layout file does not exist.");
        }

        try
        {
            string json = File.ReadAllText(filePath);
            WidgetSettings? parsed = JsonSerializer.Deserialize<WidgetSettings>(json, SerializerOptions);
            if (parsed is null)
            {
                return new LayoutImportResult(false, null, "Layout file is empty or invalid.");
            }

            IReadOnlyList<MonitorInfoModel> activeMonitors = monitors ?? MonitorService.GetMonitors();
            WidgetSettings sanitized = Sanitize(parsed, activeMonitors);
            return new LayoutImportResult(true, sanitized, "Widget layout imported.");
        }
        catch (JsonException)
        {
            return new LayoutImportResult(false, null, "Invalid JSON in layout file.");
        }
        catch (IOException ex)
        {
            return new LayoutImportResult(false, null, $"Could not read layout file: {ex.Message}");
        }
    }

    public static WidgetSettings Sanitize(WidgetSettings raw, IReadOnlyList<MonitorInfoModel> monitors)
    {
        ArgumentNullException.ThrowIfNull(raw);
        ArgumentNullException.ThrowIfNull(monitors);

        var result = new WidgetSettings
        {
            Locked = raw.Locked,
            EditMode = !raw.Locked && raw.EditMode,
            GridSize = raw.GridSize is 8 or 16 ? raw.GridSize : WidgetSettings.DefaultGridSize,
            Enabled = raw.Enabled is not null
                ? new Dictionary<string, bool>(raw.Enabled, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase),
            Layouts = new List<WidgetLayout>()
        };

        if (raw.Layouts is null)
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (WidgetLayout layout in raw.Layouts)
        {
            if (string.IsNullOrWhiteSpace(layout.Id) || !seen.Add(layout.Id))
            {
                continue;
            }

            MonitorInfoModel monitor = MonitorService.ResolveMonitor(monitors, layout.Monitor);
            double w = double.IsFinite(layout.W) ? layout.W : 260;
            double h = double.IsFinite(layout.H) ? layout.H : 140;
            double x = double.IsFinite(layout.X) ? layout.X : 0;
            double y = double.IsFinite(layout.Y) ? layout.Y : 0;

            (double cx, double cy, double cw, double ch) = MonitorService.ClampToWorkArea(
                x, y, w, h,
                monitor.WorkAreaDip,
                WidgetWindow.MinWidgetWidth,
                WidgetWindow.MinWidgetHeight);

            result.Layouts.Add(new WidgetLayout(layout.Id, cx, cy, cw, ch, monitor.DeviceName));
        }

        return result;
    }
}
