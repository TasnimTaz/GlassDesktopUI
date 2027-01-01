using System.Drawing;
using System.Windows;
using WinForms = System.Windows.Forms;

namespace Shell.App.Services;

/// <summary>
/// Manages the Windows system tray icon and context menu for quick navigation.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly WinForms.ContextMenuStrip _menu;
    private bool _disposed;

    public TrayIconService(
        Action onOpenControlCenter,
        Action onOpenFiles,
        Action onOpenDashboard,
        Action onOpenSettings,
        Action onToggleDock,
        Action onToggleWidgets,
        Action onToggleEditMode,
        Action onExit)
    {
        _menu = new WinForms.ContextMenuStrip();
        _menu.Items.Add("Open Control Center", null, (_, _) => onOpenControlCenter());
        _menu.Items.Add("File Manager", null, (_, _) => onOpenFiles());
        _menu.Items.Add("System Dashboard", null, (_, _) => onOpenDashboard());
        _menu.Items.Add("Settings", null, (_, _) => onOpenSettings());
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        _menu.Items.Add("Show / Hide Dock", null, (_, _) => onToggleDock());
        _menu.Items.Add("Show / Hide Widgets", null, (_, _) => onToggleWidgets());
        _menu.Items.Add("Toggle Widget Edit Mode", null, (_, _) => onToggleEditMode());
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        _menu.Items.Add("Exit", null, (_, _) => onExit());

        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = LoadAppIcon(),
            Text = "Glass Desktop UI",
            ContextMenuStrip = _menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => onOpenControlCenter();
    }

    private static Icon LoadAppIcon()
    {
        try
        {
            var uri = new Uri("pack://application:,,,/Shell.App;component/Resources/app.ico");
            Stream? stream = System.Windows.Application.GetResourceStream(uri)?.Stream;
            if (stream is not null)
            {
                return new Icon(stream);
            }
        }
        catch (Exception)
        {
            // Fall through to the built-in icon if the embedded resource is unavailable.
        }

        return SystemIcons.Application;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
    }
}
