using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CommissionManager.Domain;

namespace CommissionManager.App;

internal static class NumericEntry
{
    public static void Attach(TextBox box, bool fraction)
    {
        box.FlowDirection = FlowDirection.LeftToRight;
        box.TextAlignment = TextAlignment.Right;
        bool formatting = false;
        box.SetCurrentValue(TextBox.TextProperty, NumericInput.FormatEditing(box.Text, fraction));
        box.TextChanged += (_, _) =>
        {
            if (formatting) return;
            string old = box.Text;
            string formatted = NumericInput.FormatEditing(old, fraction);
            if (old == formatted) return;
            int left = LogicalOffset(old, box.SelectionStart);
            int right = LogicalOffset(old, box.SelectionStart + box.SelectionLength);
            formatting = true;
            try
            {
                box.SetCurrentValue(TextBox.TextProperty, formatted);
                int start = VisualOffset(formatted, left);
                box.Select(start, VisualOffset(formatted, right) - start);
            }
            finally { formatting = false; }
        };
        box.PreviewTextInput += (_, e) =>
        {
            string text = EnglishDates.Latin(e.Text);
            e.Handled = text.Any(c => c is < '0' or > '9')
                && !(fraction && text == "." && !UnselectedText().Contains('.'));
        };
        DataObject.AddPastingHandler(box, (_, e) =>
        {
            string? text = e.DataObject.GetData(DataFormats.UnicodeText) as string;
            if (text is null || !NumericInput.TryParse(text, out decimal value) || value < 0
                || (!fraction && EnglishDates.Latin(text).Contains('.')))
            {
                e.CancelCommand();
                return;
            }
            text = EnglishDates.Latin(text.Trim()).TrimStart('+').Replace(",", "", StringComparison.Ordinal);
            if (text.StartsWith('-') || (text.Contains('.') && UnselectedText().Contains('.')))
            {
                e.CancelCommand();
                return;
            }
            var data = new DataObject(DataFormats.UnicodeText, text);
            e.DataObject = data;
            e.FormatToApply = DataFormats.UnicodeText;
        });
        box.PreviewKeyDown += (_, e) =>
        {
            if (box.SelectionLength != 0 || Keyboard.Modifiers != ModifierKeys.None) return;
            int caret = box.CaretIndex;
            if (e.Key == Key.Back && caret > 1 && box.Text[caret - 1] == ',')
                box.Select(caret - 2, 2);
            else if (e.Key == Key.Delete && caret + 1 < box.Text.Length && box.Text[caret] == ',')
                box.Select(caret, 2);
        };

        string UnselectedText() => EnglishDates.Latin(box.Text.Remove(box.SelectionStart, box.SelectionLength));
    }

    private static int LogicalOffset(string text, int index) => text.Take(index).Count(c => c is not (',' or '٬'));

    private static int VisualOffset(string text, int offset)
    {
        int index = 0;
        while (index < text.Length && offset > 0)
        {
            if (text[index] != ',') offset--;
            index++;
        }
        return index;
    }
}
