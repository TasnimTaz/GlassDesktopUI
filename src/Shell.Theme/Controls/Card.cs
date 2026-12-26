using System.Windows;
using System.Windows.Controls;

namespace Shell.Theme.Controls;

/// <summary>Glass card container with hover animation and 20px corner radius.</summary>
public class Card : ContentControl
{
    static Card()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(Card),
            new FrameworkPropertyMetadata(typeof(Card)));
    }
}
