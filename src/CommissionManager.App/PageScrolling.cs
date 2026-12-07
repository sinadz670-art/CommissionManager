using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace CommissionManager.App;

// A vertical page owns the wheel when a child has exhausted its own scroll range.
internal sealed class PageScrollViewer : ScrollViewer
{
    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) || e.Delta == 0) return;

        bool overClosedChoice = false;
        for (DependencyObject? element = e.OriginalSource as DependencyObject;
            element is not null && element != this; element = GetEventParent(element))
        {
            if (element is ComboBox choice)
            {
                if (choice.IsDropDownOpen) return;
                overClosedChoice = true;
            }
            if (element is ScrollViewer child && CanScroll(child, e.Delta)) return;
        }

        if (!CanScroll(this, e.Delta))
        {
            e.Handled = overClosedChoice;
            return;
        }
        int lines = SystemParameters.WheelScrollLines;
        if (lines < 0)
        {
            if (e.Delta > 0) PageUp(); else PageDown();
        }
        else if (lines > 0)
        {
            ScrollToVerticalOffset(VerticalOffset - e.Delta / 120d * lines * 16);
        }
        e.Handled = true;
    }

    private static bool CanScroll(ScrollViewer viewer, int delta) => delta > 0
        ? viewer.VerticalOffset > 0.1
        : viewer.VerticalOffset < viewer.ScrollableHeight - 0.1;

    private static DependencyObject? GetEventParent(DependencyObject item) => item switch
    {
        Visual or Visual3D => VisualTreeHelper.GetParent(item),
        FrameworkContentElement content => content.Parent,
        _ => LogicalTreeHelper.GetParent(item)
    };
}
