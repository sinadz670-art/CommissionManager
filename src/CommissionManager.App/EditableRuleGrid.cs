using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using CommissionManager.Domain;

namespace CommissionManager.App;

public partial class MainWindow
{
    private static void StyleRuleGrid(DataGrid grid, bool readOnly)
    {
        grid.GridLinesVisibility = DataGridGridLinesVisibility.All;
        grid.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty, "ControlStrokeColorDefaultBrush");
        grid.SetResourceReference(DataGrid.VerticalGridLinesBrushProperty, "ControlStrokeColorDefaultBrush");
        grid.RowHeight = 44;
        grid.FontSize = 15;
        grid.CanUserReorderColumns = false;
        grid.CanUserSortColumns = false;
        grid.MaxWidth = 960;
        grid.HorizontalAlignment = HorizontalAlignment.Stretch;
        grid.SetResourceReference(DataGrid.AlternatingRowBackgroundProperty, "LayerFillColorDefaultBrush");
        grid.SelectionUnit = DataGridSelectionUnit.Cell;
        KeyboardNavigation.SetTabNavigation(grid, KeyboardNavigationMode.Continue);
        foreach (DataGridTextColumn column in grid.Columns.Cast<DataGridTextColumn>())
        {
            bool numeric = column.DisplayIndex != 0;
            var display = new Style(typeof(TextBlock), DataGridTextColumn.DefaultElementStyle);
            display.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(9, 0, 9, 0)));
            display.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
            if (numeric)
            {
                display.Setters.Add(new Setter(FlowDirectionProperty, FlowDirection.LeftToRight));
                display.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Right));
            }
            column.ElementStyle = display;
            column.MinWidth = numeric ? 142 : 130;
            var input = new Style(typeof(TextBox), DataGridTextColumn.DefaultEditingElementStyle);
            input.Setters.Add(new Setter(FontSizeProperty, 15d));
            input.Setters.Add(new Setter(VerticalContentAlignmentProperty, VerticalAlignment.Center));
            if (numeric)
            {
                input.Setters.Add(new Setter(FlowDirectionProperty, FlowDirection.LeftToRight));
                input.Setters.Add(new Setter(TextBox.TextAlignmentProperty, TextAlignment.Right));
            }
            column.EditingElementStyle = input;
            var cell = new Style(typeof(DataGridCell));
            cell.Setters.Add(new Setter(BorderThicknessProperty, new Thickness(1)));
            cell.Setters.Add(new Setter(BorderBrushProperty, new DynamicResourceExtension("ControlStrokeColorDefaultBrush")));
            if (!readOnly)
                cell.Setters.Add(new Setter(BackgroundProperty, new DynamicResourceExtension("ControlFillColorDefaultBrush")));
            if (!numeric)
            {
                var locked = new DataTrigger { Binding = new Binding(nameof(LevelEdit.IsStandard)), Value = true };
                locked.Setters.Add(new Setter(BackgroundProperty, new DynamicResourceExtension("LayerFillColorDefaultBrush")));
                locked.Setters.Add(new Setter(FontWeightProperty, FontWeights.SemiBold));
                cell.Triggers.Add(locked);
            }
            var selection = new Trigger { Property = DataGridCell.IsSelectedProperty, Value = true };
            selection.Setters.Add(new Setter(BorderBrushProperty, new DynamicResourceExtension("AccentFillColorDefaultBrush")));
            selection.Setters.Add(new Setter(BorderThicknessProperty, new Thickness(2)));
            cell.Triggers.Add(selection);
            var focus = new Trigger { Property = IsKeyboardFocusWithinProperty, Value = true };
            focus.Setters.Add(new Setter(BorderBrushProperty, new DynamicResourceExtension("AccentFillColorDefaultBrush")));
            focus.Setters.Add(new Setter(BorderThicknessProperty, new Thickness(2)));
            cell.Triggers.Add(focus);
            column.CellStyle = cell;
        }
    }

    private static bool CanEditCell(DataGrid grid, object item, DataGridColumn column) =>
        !grid.IsReadOnly && grid.IsEnabled && !column.IsReadOnly && column.Visibility == Visibility.Visible
        && !(column.DisplayIndex == 0 && item is LevelEdit { IsStandard: true });

    private static bool CommitGrid(DataGrid grid) =>
        grid.CommitEdit(DataGridEditingUnit.Cell, true) && grid.CommitEdit(DataGridEditingUnit.Row, true);

    private static void SelectRuleCell(DataGrid grid, object item, DataGridColumn column)
    {
        // This grid selects cells. Selecting a row leaves its virtualized container in an invalid state.
        var cell = new DataGridCellInfo(item, column);
        grid.CurrentCell = cell;
        grid.SelectedCells.Clear();
        grid.SelectedCells.Add(cell);
        grid.ScrollIntoView(item, column);
    }

    private static void EnableRuleTabNavigation(IReadOnlyList<DataGrid> grids)
    {
        foreach (var grid in grids)
        {
            grid.PreviewKeyDown += (_, e) =>
            {
                if (e.Key is not (Key.Tab or Key.Enter) || grid.IsReadOnly) return;
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    CommitGrid(grid);
                    return;
                }
                if ((Keyboard.Modifiers & ~ModifierKeys.Shift) != ModifierKeys.None) return;
                var active = grid.CurrentCell;
                var cells = grids.SelectMany(table => table.Items.Cast<LevelEdit>().SelectMany(item => table.Columns
                    .OrderBy(col => col.DisplayIndex).Where(col => CanEditCell(table, item, col))
                    .Select(col => (Table: table, Item: item, Column: col)))).ToArray();
                bool backwards = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
                int index = Array.FindIndex(cells, point => point.Table == grid && point.Item == active.Item && point.Column == active.Column);
                int next = index < 0 ? FindNearest(backwards) : index + (backwards ? -1 : 1);
                e.Handled = true;
                if (!CommitGrid(grid)) return;
                if (next < 0 || next >= cells.Length)
                {
                    grid.MoveFocus(new TraversalRequest(backwards ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next));
                    return;
                }
                var destination = cells[next];
                SelectRuleCell(destination.Table, destination.Item, destination.Column);
                destination.Table.UpdateLayout();
                destination.Table.Focus();
                destination.Table.BeginEdit();

                int FindNearest(bool reverse)
                {
                    int row = grid.Items.IndexOf(active.Item);
                    int column = active.Column?.DisplayIndex ?? (reverse ? int.MaxValue : -1);
                    bool SameGrid((DataGrid Table, LevelEdit Item, DataGridColumn Column) point) => point.Table == grid;
                    if (!reverse)
                        return Array.FindIndex(cells, point => SameGrid(point) &&
                            (grid.Items.IndexOf(point.Item) > row ||
                                (grid.Items.IndexOf(point.Item) == row && point.Column.DisplayIndex > column)));
                    return Array.FindLastIndex(cells, point => SameGrid(point) &&
                        (grid.Items.IndexOf(point.Item) < row ||
                            (grid.Items.IndexOf(point.Item) == row && point.Column.DisplayIndex < column)));
                }
            };
        }
    }
}
