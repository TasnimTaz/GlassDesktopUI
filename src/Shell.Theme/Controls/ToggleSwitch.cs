using System.Windows;
using System.Windows.Controls.Primitives;

namespace Shell.Theme.Controls;

/// <summary>Two-state glass toggle styled in Themes/Generic.xaml.</summary>
public class ToggleSwitch : ToggleButton
{
    static ToggleSwitch()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(ToggleSwitch),
            new FrameworkPropertyMetadata(typeof(ToggleSwitch)));
    }
}
