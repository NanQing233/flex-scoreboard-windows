using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace FlexScoreboard.Controls;

/// <summary>
/// Minimal variable-width wrapping panel for score-card badges. Unlike VariableSizedWrapGrid it
/// measures every child at its own desired width, so short labels never clip to the first item's
/// cell width. Spacing is supplied by the child margins.
/// </summary>
public sealed class BadgeWrapPanel : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        double x = 0, y = 0, lineHeight = 0, width = 0;
        foreach (UIElement child in Children)
        {
            if (child.Visibility == Visibility.Collapsed) continue;
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var desired = child.DesiredSize;
            if (x > 0 && x + desired.Width > availableSize.Width)
            {
                width = Math.Max(width, x);
                x = 0;
                y += lineHeight;
                lineHeight = 0;
            }
            x += desired.Width;
            lineHeight = Math.Max(lineHeight, desired.Height);
        }
        width = Math.Max(width, x);
        return new Size(Math.Min(width, availableSize.Width), y + lineHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double x = 0, y = 0, lineHeight = 0;
        foreach (UIElement child in Children)
        {
            if (child.Visibility == Visibility.Collapsed) continue;
            var desired = child.DesiredSize;
            if (x > 0 && x + desired.Width > finalSize.Width)
            {
                x = 0;
                y += lineHeight;
                lineHeight = 0;
            }
            child.Arrange(new Rect(x, y, desired.Width, desired.Height));
            x += desired.Width;
            lineHeight = Math.Max(lineHeight, desired.Height);
        }
        return finalSize;
    }
}
