using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace Shell.Theme.Windows;

/// <summary>
/// Base window providing a custom title bar with WindowChrome drag/resize and
/// Windows 11 acrylic backdrop, falling back to a solid theme color otherwise.
/// </summary>
public class GlassWindow : Window
{
    public const int DwmwaSystemBackdropType = 38;
    public const int DwmSystemBackdropAcrylic = 3;
    private const int Windows11Build = 22621;
    private const double CaptionHeight = 40;

    static GlassWindow()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(GlassWindow),
            new FrameworkPropertyMetadata(typeof(GlassWindow)));
    }

    public GlassWindow()
    {
        UseLayoutRounding = true;
        // WindowChrome provides the caption drag/snap/resize behavior. A borderless
        // HWND removes WS_CAPTION so DWM does not draw a second set of native
        // caption buttons over the custom ones in the GlassWindow template.
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanResize;

        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            GlassFrameThickness = new Thickness(-1),
            CaptionHeight = CaptionHeight,
            ResizeBorderThickness = new Thickness(6),
            CornerRadius = new CornerRadius(16),
            UseAeroCaptionButtons = false
        });

        SourceInitialized += OnSourceInitialized;
        StateChanged += OnStateChanged;
    }

    public bool IsAcrylicEnabled { get; private set; }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        HwndSource? source = HwndSource.FromHwnd(hwnd);
        if (source?.CompositionTarget is not null)
        {
            source.CompositionTarget.BackgroundColor = Colors.Transparent;
        }

        if (Environment.OSVersion.Version.Build >= Windows11Build)
        {
            int acrylic = DwmSystemBackdropAcrylic;
            int result = Interop.DwmApi.DwmSetWindowAttribute(
                hwnd,
                DwmwaSystemBackdropType,
                ref acrylic,
                sizeof(int));
            IsAcrylicEnabled = result >= 0;
        }

        if (IsAcrylicEnabled)
        {
            SetCurrentValue(BackgroundProperty, Brushes.Transparent);
        }
        else
        {
            // The style's {DynamicResource GlassFallbackBrush} takes over and stays live.
            ClearValue(BackgroundProperty);
        }
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        WindowChrome? chrome = WindowChrome.GetWindowChrome(this);
        if (chrome is null)
        {
            return;
        }

        chrome.ResizeBorderThickness = WindowState == WindowState.Maximized
            ? new Thickness(0)
            : new Thickness(6);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // With WindowStyle.None there is no system menu; keep Alt+F4 working
        // consistently (including windows whose Closing handler hides to tray).
        if (e.Key == Key.System && e.SystemKey == Key.F4)
        {
            Close();
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        HookButton("PART_MinimizeButton", static w => w.WindowState = WindowState.Minimized);
        HookButton("PART_MaximizeButton", static w => w.WindowState =
            w.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
        HookButton("PART_CloseButton", static w => w.Close());
    }

    private void HookButton(string partName, Action<GlassWindow> action)
    {
        if (GetTemplateChild(partName) is System.Windows.Controls.Button button)
        {
            button.Click += (_, _) => action(this);
        }
    }
}
