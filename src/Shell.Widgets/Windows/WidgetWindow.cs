using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Shell.Widgets.Services;

namespace Shell.Widgets.Windows;

/// <summary>
/// Borderless translucent widget window with cached wallpaper blur, custom drag,
/// 8px edge/corner resize handles, and edit-mode grid snapping.
/// </summary>
public sealed class WidgetWindow : Window
{
    // Large enough to show the clock date, calendar grid, and App Launcher controls
    // without clipping at 100% and 150% Windows scaling.
    public const double MinWidgetWidth = 260;
    public const double MinWidgetHeight = 160;

    public static readonly DependencyProperty WidgetTitleProperty = DependencyProperty.Register(
        nameof(WidgetTitle), typeof(string), typeof(WidgetWindow), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty IsEditModeProperty = DependencyProperty.Register(
        nameof(IsEditMode), typeof(bool), typeof(WidgetWindow), new PropertyMetadata(false));

    public static readonly DependencyProperty IsLockedProperty = DependencyProperty.Register(
        nameof(IsLocked), typeof(bool), typeof(WidgetWindow), new PropertyMetadata(false));

    public static readonly DependencyProperty GridSizeProperty = DependencyProperty.Register(
        nameof(GridSize), typeof(double), typeof(WidgetWindow), new PropertyMetadata(8.0));

    public static readonly DependencyProperty BackdropBrushProperty = DependencyProperty.Register(
        nameof(BackdropBrush), typeof(Brush), typeof(WidgetWindow), new PropertyMetadata(null));

    private bool _suppressLayoutNotification;

    static WidgetWindow()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(WidgetWindow),
            new FrameworkPropertyMetadata(typeof(WidgetWindow)));
    }

    public WidgetWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        Background = Brushes.Transparent;
        UseLayoutRounding = true;
        MinWidth = MinWidgetWidth;
        MinHeight = MinWidgetHeight;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        // Alt+F4 would close the window without informing WidgetHost, leaving a stale entry in _windows.
        if (e.Key == Key.System && e.SystemKey == Key.F4)
        {
            e.Handled = true;
        }

        base.OnPreviewKeyDown(e);
    }

    public string WidgetId { get; set; } = string.Empty;

    public string WidgetTitle
    {
        get => (string)GetValue(WidgetTitleProperty);
        set => SetValue(WidgetTitleProperty, value);
    }

    public bool IsEditMode
    {
        get => (bool)GetValue(IsEditModeProperty);
        set => SetValue(IsEditModeProperty, value);
    }

    public bool IsLocked
    {
        get => (bool)GetValue(IsLockedProperty);
        set => SetValue(IsLockedProperty, value);
    }

    public double GridSize
    {
        get => (double)GetValue(GridSizeProperty);
        set => SetValue(GridSizeProperty, value);
    }

    public Brush? BackdropBrush
    {
        get => (Brush?)GetValue(BackdropBrushProperty);
        set => SetValue(BackdropBrushProperty, value);
    }

    public event EventHandler? LayoutCommitted;
    public event EventHandler? HideRequested;

    public void SetBoundsSilently(double left, double top, double width, double height)
    {
        _suppressLayoutNotification = true;
        try
        {
            Left = left;
            Top = top;
            Width = width;
            Height = height;
        }
        finally
        {
            _suppressLayoutNotification = false;
        }
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        if (GetTemplateChild("PART_Header") is UIElement header)
        {
            header.MouseLeftButtonDown += OnHeaderMouseLeftButtonDown;
        }

        if (GetTemplateChild("PART_HideButton") is Button hideButton)
        {
            hideButton.Click += (_, _) => HideRequested?.Invoke(this, EventArgs.Empty);
        }

        HookThumb("PART_ResizeLeft", -1, 0, true, false);
        HookThumb("PART_ResizeRight", 1, 0, false, false);
        HookThumb("PART_ResizeTop", 0, -1, false, true);
        HookThumb("PART_ResizeBottom", 0, 1, false, false);
        HookThumb("PART_ResizeTopLeft", -1, -1, true, true);
        HookThumb("PART_ResizeTopRight", 1, -1, false, true);
        HookThumb("PART_ResizeBottomLeft", -1, 1, true, false);
        HookThumb("PART_ResizeBottomRight", 1, 1, false, false);
    }

    private void OnHeaderMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsLocked || e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        DragMove();
        SnapPositionIfEditMode();
        if (!_suppressLayoutNotification)
        {
            LayoutCommitted?.Invoke(this, EventArgs.Empty);
        }
    }

    private void SnapPositionIfEditMode()
    {
        if (!IsEditMode || GridSize <= 0)
        {
            return;
        }

        Left = GridSnap.Snap(Left, GridSize);
        Top = GridSnap.Snap(Top, GridSize);
    }

    private void HookThumb(string partName, int dx, int dy, bool moveLeft, bool moveTop)
    {
        if (GetTemplateChild(partName) is not Thumb thumb)
        {
            return;
        }

        thumb.DragDelta += (_, args) => OnResizeDelta(args, dx, dy, moveLeft, moveTop);
        thumb.DragCompleted += (_, _) =>
        {
            if (IsEditMode && !IsLocked && GridSize > 0)
            {
                (double sx, double sy, double sw, double sh) = GridSnap.SnapRect(
                    Left, Top, Width, Height, GridSize, MinWidgetWidth, MinWidgetHeight);
                Left = sx;
                Top = sy;
                Width = sw;
                Height = sh;
            }

            if (!_suppressLayoutNotification)
            {
                LayoutCommitted?.Invoke(this, EventArgs.Empty);
            }
        };
    }

    private void OnResizeDelta(DragDeltaEventArgs args, int dx, int dy, bool moveLeft, bool moveTop)
    {
        if (IsLocked || !IsEditMode)
        {
            return;
        }

        if (dx != 0)
        {
            double deltaW = moveLeft ? -args.HorizontalChange : args.HorizontalChange;
            double nextW = Math.Max(MinWidgetWidth, Width + deltaW);
            if (moveLeft)
            {
                double appliedDelta = nextW - Width;
                Left -= appliedDelta;
            }

            Width = nextW;
        }

        if (dy != 0)
        {
            double deltaH = moveTop ? -args.VerticalChange : args.VerticalChange;
            double nextH = Math.Max(MinWidgetHeight, Height + deltaH);
            if (moveTop)
            {
                double appliedDelta = nextH - Height;
                Top -= appliedDelta;
            }

            Height = nextH;
        }
    }
}
