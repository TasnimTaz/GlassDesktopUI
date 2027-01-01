using System.Windows;
using Microsoft.Win32;
using Shell.Widgets.Interfaces;
using Shell.Widgets.Models;
using Shell.Widgets.Services;
using Shell.Widgets.Windows;

namespace Shell.Widgets.Host;

/// <summary>
/// Manages borderless widget windows, multi-monitor DIP placement, layout persistence,
/// and cached wallpaper blur backdrops.
/// </summary>
public sealed class WidgetHost : IDisposable
{
    public const double DefaultColumnWidth = 280;
    public const double DefaultGap = 12;
    public const double DefaultEdgeMargin = 16;

    private readonly IWidgetLayoutStore _layoutStore;
    private readonly WallpaperBackdropService _backdropService;
    private readonly IReadOnlyList<WidgetDescriptor> _descriptors;
    private readonly Dictionary<string, WidgetWindow> _windows = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IWidget> _widgets = new(StringComparer.OrdinalIgnoreCase);
    private WidgetSettings _settings = WidgetSettings.CreateDefault();
    private IReadOnlyList<MonitorInfoModel> _monitors = Array.Empty<MonitorInfoModel>();
    private Rect _virtualBounds;
    private bool _initialized;
    private bool _disposed;

    public WidgetHost(
        IWidgetLayoutStore layoutStore,
        WallpaperBackdropService backdropService,
        IEnumerable<WidgetDescriptor> descriptors)
    {
        ArgumentNullException.ThrowIfNull(layoutStore);
        ArgumentNullException.ThrowIfNull(backdropService);
        ArgumentNullException.ThrowIfNull(descriptors);

        _layoutStore = layoutStore;
        _backdropService = backdropService;
        _descriptors = descriptors.ToList();
    }

    public WidgetSettings Settings => _settings;

    public IReadOnlyList<WidgetDescriptor> Descriptors => _descriptors;

    public bool AreWidgetsVisible { get; private set; } = true;

    public event EventHandler? SettingsChanged;

    public void SetAllWidgetsVisible(bool visible)
    {
        AreWidgetsVisible = visible;
        foreach (WidgetWindow window in _windows.Values)
        {
            if (visible)
            {
                if (!window.IsVisible)
                {
                    window.Show();
                }
            }
            else if (window.IsVisible)
            {
                window.Hide();
            }
        }
    }

    public static List<WidgetLayout> ComputeDefaultLayouts(
        IReadOnlyList<WidgetDescriptor> descriptors,
        IReadOnlyList<MonitorInfoModel> monitors)
    {
        MonitorInfoModel primary = MonitorService.ResolveMonitor(monitors, null);
        Rect work = primary.WorkAreaDip;
        double width = Math.Min(DefaultColumnWidth, Math.Max(WidgetWindow.MinWidgetWidth, work.Width - DefaultEdgeMargin * 2));
        double x = Math.Max(0, work.Width - width - DefaultEdgeMargin);
        double y = DefaultEdgeMargin;

        var layouts = new List<WidgetLayout>(descriptors.Count);
        foreach (WidgetDescriptor d in descriptors)
        {
            double h = d.DefaultHeight;
            if (y + h > work.Height - DefaultEdgeMargin && layouts.Count > 0)
            {
                // Wrap to a second column to the left if vertical space runs out.
                x = Math.Max(0, x - width - DefaultGap);
                y = DefaultEdgeMargin;
            }

            (double cx, double cy, double cw, double ch) = MonitorService.ClampToWorkArea(
                x, y, width, h, work, WidgetWindow.MinWidgetWidth, WidgetWindow.MinWidgetHeight);

            layouts.Add(new WidgetLayout(d.Id, cx, cy, cw, ch, primary.DeviceName));
            y += ch + DefaultGap;
        }

        return layouts;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        _settings = _layoutStore.Load();
        if (MigrateLayouts(_settings, MonitorService.GetMonitors(), _descriptors))
        {
            _layoutStore.Save(_settings);
        }

        _backdropService.BackdropUpdated += OnBackdropUpdated;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        await _backdropService.EnsureLoadedAsync(cancellationToken);
        SyncWindows();
    }

    public bool IsWidgetEnabled(string id)
    {
        return _settings.Enabled.TryGetValue(id, out bool enabled) ? enabled : true;
    }

    public void SetWidgetEnabled(string id, bool enabled)
    {
        _settings.Enabled[id] = enabled;
        _layoutStore.Save(_settings);
        SyncWindows();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetLocked(bool locked)
    {
        _settings.Locked = locked;
        if (locked)
        {
            _settings.EditMode = false;
        }

        _layoutStore.Save(_settings);
        ApplyWindowModes();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetEditMode(bool editMode)
    {
        _settings.EditMode = !_settings.Locked && editMode;
        _layoutStore.Save(_settings);
        ApplyWindowModes();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetGridSize(double gridSize)
    {
        _settings.GridSize = gridSize is 8 or 16 ? gridSize : WidgetSettings.DefaultGridSize;
        _layoutStore.Save(_settings);
        ApplyWindowModes();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ResetLayout()
    {
        IReadOnlyList<MonitorInfoModel> monitors = MonitorService.GetMonitors();
        _settings.Layouts = ComputeDefaultLayouts(_descriptors, monitors);
        foreach (WidgetDescriptor d in _descriptors)
        {
            _settings.Enabled[d.Id] = true;
        }

        _layoutStore.Save(_settings);
        SyncWindows();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ImportSettings(WidgetSettings imported)
    {
        ArgumentNullException.ThrowIfNull(imported);
        IReadOnlyList<MonitorInfoModel> monitors = MonitorService.GetMonitors();
        _settings = WidgetLayoutImportExportService.Sanitize(imported, monitors);
        MigrateLayouts(_settings, monitors, _descriptors);
        _layoutStore.Save(_settings);
        SyncWindows();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task RefreshBackdropAsync()
    {
        _backdropService.Invalidate();
        await _backdropService.EnsureLoadedAsync();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _backdropService.BackdropUpdated -= OnBackdropUpdated;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;

        foreach (WidgetWindow window in _windows.Values.ToList())
        {
            window.Close();
        }

        _windows.Clear();
        foreach (IWidget widget in _widgets.Values)
        {
            if (widget is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        _widgets.Clear();
    }

    /// <summary>
    /// Fills missing enabled flags/layouts and migrates persisted layouts saved with
    /// older minimum sizes or off-work-area positions. Returns true when modified.
    /// </summary>
    public static bool MigrateLayouts(
        WidgetSettings settings,
        IReadOnlyList<MonitorInfoModel> monitors,
        IReadOnlyList<WidgetDescriptor> descriptors)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(monitors);
        ArgumentNullException.ThrowIfNull(descriptors);

        List<WidgetLayout> defaults = ComputeDefaultLayouts(descriptors, monitors);
        bool migrated = false;

        foreach (WidgetDescriptor d in descriptors)
        {
            if (!settings.Enabled.ContainsKey(d.Id))
            {
                settings.Enabled[d.Id] = true;
                migrated = true;
            }

            int index = settings.Layouts.FindIndex(
                l => string.Equals(l.Id, d.Id, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                WidgetLayout? def = defaults.FirstOrDefault(l => string.Equals(l.Id, d.Id, StringComparison.OrdinalIgnoreCase));
                if (def is not null)
                {
                    settings.Layouts.Add(def);
                    migrated = true;
                }

                continue;
            }

            WidgetLayout existing = settings.Layouts[index];
            MonitorInfoModel monitor = MonitorService.ResolveMonitor(monitors, existing.Monitor);
            (double cx, double cy, double cw, double ch) = MonitorService.ClampToWorkArea(
                existing.X, existing.Y, existing.W, existing.H,
                monitor.WorkAreaDip,
                WidgetWindow.MinWidgetWidth,
                WidgetWindow.MinWidgetHeight);

            if (Math.Abs(cx - existing.X) > 0.01 || Math.Abs(cy - existing.Y) > 0.01 ||
                Math.Abs(cw - existing.W) > 0.01 || Math.Abs(ch - existing.H) > 0.01 ||
                !string.Equals(monitor.DeviceName, existing.Monitor, StringComparison.OrdinalIgnoreCase))
            {
                settings.Layouts[index] = new WidgetLayout(d.Id, cx, cy, cw, ch, monitor.DeviceName);
                migrated = true;
            }
        }

        return migrated;
    }

    private void SyncWindows()
    {
        // Keep the monitor list in sync so LocationChanged/SizeChanged always use the current layout.
        _monitors = MonitorService.GetMonitors();
        _virtualBounds = MonitorService.GetVirtualScreenDipBounds(_monitors);
        IReadOnlyList<MonitorInfoModel> monitors = _monitors;
        Rect virtualBounds = _virtualBounds;

        foreach (WidgetDescriptor d in _descriptors)
        {
            bool enabled = IsWidgetEnabled(d.Id);
            if (!enabled)
            {
                if (_windows.TryGetValue(d.Id, out WidgetWindow? existing))
                {
                    existing.Close();
                    _windows.Remove(d.Id);
                }

                if (_widgets.TryGetValue(d.Id, out IWidget? oldWidget))
                {
                    if (oldWidget is IDisposable disposable)
                    {
                        disposable.Dispose();
                    }

                    _widgets.Remove(d.Id);
                }

                continue;
            }

            if (!_windows.TryGetValue(d.Id, out WidgetWindow? window))
            {
                IWidget widget = d.Factory();
                _widgets[d.Id] = widget;

                window = new WidgetWindow
                {
                    WidgetId = d.Id,
                    WidgetTitle = widget.Title,
                    Content = widget.View,
                    IsEditMode = _settings.EditMode && !_settings.Locked,
                    IsLocked = _settings.Locked,
                    GridSize = _settings.GridSize
                };
                window.HideRequested += (_, _) => SetWidgetEnabled(d.Id, false);
                window.LayoutCommitted += (_, _) => OnWindowLayoutCommitted(window);
                window.LocationChanged += (_, _) => UpdateWindowBackdrop(window, _monitors, _virtualBounds);
                window.SizeChanged += (_, _) => UpdateWindowBackdrop(window, _monitors, _virtualBounds);
                window.Closed += (_, _) =>
                {
                    if (_windows.TryGetValue(d.Id, out WidgetWindow? current) && ReferenceEquals(current, window))
                    {
                        _windows.Remove(d.Id);
                    }
                };

                _windows[d.Id] = window;
            }

            WidgetLayout layout = GetOrCreateLayout(d, monitors);
            MonitorInfoModel monitor = MonitorService.ResolveMonitor(monitors, layout.Monitor);
            (double cx, double cy, double cw, double ch) = MonitorService.ClampToWorkArea(
                layout.X, layout.Y, layout.W, layout.H,
                monitor.WorkAreaDip,
                WidgetWindow.MinWidgetWidth,
                WidgetWindow.MinWidgetHeight);

            double screenX = monitor.WorkAreaDip.Left + cx;
            double screenY = monitor.WorkAreaDip.Top + cy;

            window.SetBoundsSilently(screenX, screenY, cw, ch);
            UpdateWindowBackdrop(window, monitors, virtualBounds);

            if (AreWidgetsVisible && !window.IsVisible)
            {
                window.Show();
            }
            else if (!AreWidgetsVisible && window.IsVisible)
            {
                window.Hide();
            }
        }

        ApplyWindowModes();
    }

    private WidgetLayout GetOrCreateLayout(WidgetDescriptor descriptor, IReadOnlyList<MonitorInfoModel> monitors)
    {
        WidgetLayout? existing = _settings.Layouts.FirstOrDefault(
            l => string.Equals(l.Id, descriptor.Id, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            return existing;
        }

        List<WidgetLayout> defaults = ComputeDefaultLayouts(_descriptors, monitors);
        return defaults.First(l => string.Equals(l.Id, descriptor.Id, StringComparison.OrdinalIgnoreCase));
    }

    private void ApplyWindowModes()
    {
        foreach (WidgetWindow window in _windows.Values)
        {
            window.IsLocked = _settings.Locked;
            window.IsEditMode = _settings.EditMode && !_settings.Locked;
            window.GridSize = _settings.GridSize;
        }
    }

    private void OnWindowLayoutCommitted(WidgetWindow window)
    {
        IReadOnlyList<MonitorInfoModel> monitors = MonitorService.GetMonitors();
        double centerX = window.Left + window.Width / 2.0;
        double centerY = window.Top + window.Height / 2.0;

        MonitorInfoModel monitor = monitors.FirstOrDefault(m => m.BoundsDip.Contains(centerX, centerY))
            ?? MonitorService.ResolveMonitor(monitors, null);

        double relX = window.Left - monitor.WorkAreaDip.Left;
        double relY = window.Top - monitor.WorkAreaDip.Top;

        (double cx, double cy, double cw, double ch) = MonitorService.ClampToWorkArea(
            relX, relY, window.Width, window.Height,
            monitor.WorkAreaDip,
            WidgetWindow.MinWidgetWidth,
            WidgetWindow.MinWidgetHeight);

        window.SetBoundsSilently(
            monitor.WorkAreaDip.Left + cx,
            monitor.WorkAreaDip.Top + cy,
            cw,
            ch);

        var updated = new WidgetLayout(window.WidgetId, cx, cy, cw, ch, monitor.DeviceName);
        int index = _settings.Layouts.FindIndex(
            l => string.Equals(l.Id, window.WidgetId, StringComparison.OrdinalIgnoreCase));
        if (index >= 0)
        {
            _settings.Layouts[index] = updated;
        }
        else
        {
            _settings.Layouts.Add(updated);
        }

        _layoutStore.Save(_settings);

        Rect virtualBounds = MonitorService.GetVirtualScreenDipBounds(monitors);
        UpdateWindowBackdrop(window, monitors, virtualBounds);
    }

    private void UpdateWindowBackdrop(
        WidgetWindow window,
        IReadOnlyList<MonitorInfoModel> monitors,
        Rect virtualBounds)
    {
        double centerX = window.Left + window.Width / 2.0;
        double centerY = window.Top + window.Height / 2.0;
        MonitorInfoModel monitor = monitors.FirstOrDefault(m => m.BoundsDip.Contains(centerX, centerY))
            ?? MonitorService.ResolveMonitor(monitors, null);

        var widgetRect = new Rect(window.Left, window.Top, window.Width, window.Height);
        window.BackdropBrush = _backdropService.CreateBrushForWidget(widgetRect, monitor.BoundsDip, virtualBounds);
    }

    private void OnBackdropUpdated(object? sender, EventArgs e)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            IReadOnlyList<MonitorInfoModel> monitors = MonitorService.GetMonitors();
            Rect virtualBounds = MonitorService.GetVirtualScreenDipBounds(monitors);
            foreach (WidgetWindow window in _windows.Values)
            {
                UpdateWindowBackdrop(window, monitors, virtualBounds);
            }
        });
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            _backdropService.Invalidate();
            SyncWindows();
            _ = _backdropService.EnsureLoadedAsync();
        });
    }
}
