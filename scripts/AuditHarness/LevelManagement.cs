using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Input;
using CommissionManager.App;
using CommissionManager.Domain;
using Wpf.Ui.Appearance;

internal static partial class Program
{
    internal static async Task VerifyLevelManagement(MainWindow window, WorkspaceViewModel vm, string screenshots,
        Func<string, Task> invokeButton, Func<Task> layout, Func<Task> reopenMethods)
    {
        const string first = "آزمون نگهداری سطح";
        const string second = "آزمون Method دوم";
        var results = new List<string>();
        Require((await vm.Store.Methods()).Count == 0, "Fixture must start empty.");
        await layout();
        Require(Grids().Length == 3 && Grids().All(g => g.Items.Count == 1), "Empty database should open a new method.");
        SetMethodName(first);

        for (int section = 0; section < 3; section++)
        {
            var grid = Grids()[section];
            FillStandard(grid, section);
            for (int i = 0; i < 20; i++) await GridAction(grid, "Add Tier");
            await layout();
            Require(grid.Items.Count == 21 && ReferenceEquals(grid.CurrentCell.Item, grid.Items[20]), "20 consecutive adds must select the last cell.");
            Require(grid.SelectedIndex == -1 && grid.SelectedCells.Count == 1, "Row selection in a cell-only grid.");
            for (int i = 0; i < 19; i++) await GridAction(grid, "Delete tier");
            Require(grid.Items.Count == 2, "Removal did not select the adjacent row.");
            var custom = grid.Items[1];
            await invokeButton("Save method version");
            Require((await vm.Store.Methods()).Count == 0, "A partially filled row must block saving.");
            Require(Descendants(window).OfType<TextBlock>().Count(t => t.IsVisible && t.Text.Contains("را کامل و اصلاح کنید.") &&
                t.Text.Contains("ردیف")) == 1, "Missing or repeated inline validation.");
            Edit(grid, custom, 0, "نام نخست");
            Edit(grid, custom, 0, "ویرایش لغوشده", cancel: true);
            Require(CellValue(grid, custom, 0) == "نام نخست", "Cancel must preserve the committed name.");
            Edit(grid, custom, 0, "سطح دوم");
            Edit(grid, custom, 1, section == 0 ? "1۲۵٫1۲۵" : "۲");
            Edit(grid, custom, 2, "۲۵٫1۲۵");
            if (section == 0) Edit(grid, custom, 3, "33.125");
            Edit(grid, custom, 2, "999999999");
            await invokeButton("Save method version");
            Require((await vm.Store.Methods()).Count == 0, "An out-of-range percentage must block saving.");
            Edit(grid, custom, 2, "25.125");
            await GridAction(grid, "Move up");
            Require(ReferenceEquals(grid.Items[0], custom), "Moving a row up did not move its selected item.");
            await GridAction(grid, "Move down");
            Require(ReferenceEquals(grid.Items[1], custom), "Moving a row down did not retain its selection.");
            results.Add($"Section {section + 1}: 20 consecutive adds, 19 deletions, blank/invalid save guard, rename, cancel, Persian/English decimals and reorder.");
        }
        var grids = Grids();
        Edit(grids[2], grids[2].Items[1], 2, "");
        await invokeButton("Save method version");
        Edit(grids[0], grids[0].Items[1], 1, "");
        await invokeButton("Save method version");
        var visibleErrors = Descendants(window).OfType<TextBlock>()
            .Where(t => t.IsVisible && t.Text.Contains("را کامل و اصلاح کنید.") && t.Text.Contains("ردیف")).ToArray();
        Require(visibleErrors is [{ Text: var message }] && message.Contains("Sales target multiplier"),
            "The next save must replace the previous section's warning.");
        Edit(grids[0], grids[0].Items[1], 1, "125.125");
        Edit(grids[2], grids[2].Items[1], 2, "25.125");
        results.Add("An invalid save in a different section replaced the previous inline warning.");
        await invokeButton("Save method version");
        await layout();
        var firstMethod = (await vm.Store.Methods()).Single();
        Require(firstMethod.Name == first, "First method was not persisted.");
        var saved = (await vm.Store.Method(firstMethod.Id)).Rules;
        Require(saved.Commission.Single(x => x.Name == "سطح دوم") is { SalesMultiplier: 125.125m, CommissionMultiplier: 25.125m, SupervisorMultiplier: 33.125m },
            "Stored commission values differ from editor input.");
        Require(saved.Retail.Single(x => x.Name == "سطح دوم") is { MinimumCount: 2, Multiplier: 25.125m } &&
            saved.Wholesale.Single(x => x.Name == "سطح دوم") is { MinimumCount: 2, Multiplier: 25.125m }, "Stored reward values differ from editor input.");
        Save((FrameworkElement)window.Content, Path.Combine(screenshots, "level-hotfix-light.png"));

        ApplicationThemeManager.Apply(ApplicationTheme.Dark);
        await invokeButton("Add Method");
        await layout();
        SetMethodName(second);
        for (int i = 0; i < 3; i++) FillStandard(Grids()[i], i);
        await invokeButton("Save method version");
        await layout();
        Require((await vm.Store.Methods()).Count == 2, "Second method was not persisted.");
        var tabs = Descendants(window).OfType<TabControl>().Single();
        tabs.SelectedIndex = 0;
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
        while (vm.Busy) await Task.Delay(15);
        await layout();
        if (Grids()[0].Items.Count != 2)
        {
            tabs = Descendants(window).OfType<TabControl>().Single();
            tabs.SelectedIndex = 1;
            await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
            while (vm.Busy) await Task.Delay(15);
        }
        await layout();
        Require(Grids().All(g => g.Items.Count == 2), "Switching methods did not reopen the saved rows.");
        foreach (var grid in Grids())
        {
            await GridAction(grid, "Add Tier");
            await layout();
            Require(grid.Items.Count == 3, "Adding a level to an existing method failed.");
            await GridAction(grid, "Delete tier");
        }
        await invokeButton("Save method version");
        await layout();
        await reopenMethods();
        await layout();
        Require(Grids().All(g => g.Items.Count == 2), "Saved method did not reopen correctly.");
        Save((FrameworkElement)window.Content, Path.Combine(screenshots, "level-hotfix-dark.png"));
        results.Add("Empty configuration, new method, persisted methods, control navigation and existing-method add/remove verified in light and dark.");
        File.WriteAllLines(Path.Combine(Path.GetDirectoryName(screenshots)!, "wpf-regression.txt"), results);

        DataGrid[] Grids() => Descendants(window).OfType<DataGrid>().ToArray();
        void SetMethodName(string name) => Descendants(window).OfType<TextBox>()
            .Single(box => System.Windows.Automation.AutomationProperties.GetName(box) == "Method name").Text = name;

        void FillStandard(DataGrid grid, int section)
        {
            if (section == 0) Edit(grid, grid.Items[0], 3, "12.5");
            else Edit(grid, grid.Items[0], 1, "1");
        }

        static async Task GridAction(DataGrid grid, string label)
        {
            var section = (StackPanel)VisualTreeHelper.GetParent(grid);
            var button = Descendants(section).OfType<Wpf.Ui.Controls.Button>().Single(x => Equals(x.Content, label));
            await ((IAsyncRelayCommand)button.Command).ExecuteAsync(null);
        }

        static void Edit(DataGrid grid, object item, int columnIndex, string value, bool cancel = false)
        {
            var column = grid.Columns[columnIndex];
            grid.ScrollIntoView(item, column);
            grid.UpdateLayout();
            grid.CurrentCell = new DataGridCellInfo(item, column);
            Require(grid.BeginEdit(), "Expected editable cell.");
            Require(column.GetCellContent(item) is TextBox, "Expected WPF editing element.");
            var editor = (TextBox)column.GetCellContent(item)!;
            editor.SetCurrentValue(TextBox.TextProperty, value);
            if (cancel)
                Require(grid.CancelEdit(DataGridEditingUnit.Cell) && grid.CancelEdit(DataGridEditingUnit.Row), "Cannot cancel cell edit.");
            else
                Require(grid.CommitEdit(DataGridEditingUnit.Cell, true) && grid.CommitEdit(DataGridEditingUnit.Row, true), "Cannot commit cell edit.");
        }

        static string? CellValue(DataGrid grid, object item, int columnIndex)
        {
            var binding = (Binding)((DataGridTextColumn)grid.Columns[columnIndex]).Binding;
            return (string?)item.GetType().GetProperty(binding.Path.Path)!.GetValue(item);
        }

        static IEnumerable<DependencyObject> Descendants(DependencyObject visual)
        {
            yield return visual;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(visual); i++)
                foreach (var child in Descendants(VisualTreeHelper.GetChild(visual, i))) yield return child;
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
