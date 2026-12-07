using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommissionManager.Application;
using CommissionManager.Domain;

namespace CommissionManager.App;

public partial class MainWindow
{
    private bool creatingMethod;
    private MethodDetails? copyingMethod;

    private async Task<UIElement> Methods()
    {
        var methods = await vm.Store.Methods();
        if (!creatingMethod && methods.Count == 0) creatingMethod = true;
        if (!creatingMethod && !methods.Any(m => m.Id == methodId)) methodId = methods.First().Id;
        MethodDetails? detail = creatingMethod ? copyingMethod : await vm.Store.Method(methodId);

        var toolbar = Toolbar(Action("روش جدید", async () =>
        {
            if (vm.Dirty && !Discard()) return;
            creatingMethod = true;
            copyingMethod = null;
            await Navigate(Screen.Methods, false);
        }, true));

        if (detail is not null && !creatingMethod)
        {
            toolbar.Children.Add(Action("تکثیر روش", async () =>
            {
                if (vm.Dirty && !Discard()) return;
                creatingMethod = true;
                copyingMethod = detail;
                await Navigate(Screen.Methods, false);
            }));
            if (!detail.Method.Archived)
                toolbar.Children.Add(Action("بایگانی روش", async () =>
                {
                    if (!Confirm("روش انتخابی بایگانی شود؟")) return;
                    await vm.Store.ArchiveMethod(detail.Method.Id);
                    vm.Persisted("روش بایگانی شد.");
                    await Navigate(Screen.Methods, false);
                }));
            toolbar.Children.Add(Action("حذف روش استفاده‌نشده", async () =>
            {
                if (!Confirm("روش انتخابی برای همیشه حذف شود؟")) return;
                await vm.Store.DeleteMethod(detail.Method.Id);
                vm.Persisted("روش حذف شد.");
                await Navigate(Screen.Methods, false);
            }));
        }

        var tabs = new TabControl();
        var tabItems = methods.Select(x => new TabItem { Header = x.Label, Tag = x.Id }).ToList();
        if (creatingMethod) tabItems.Add(new TabItem { Header = "روش جدید", Tag = 0L });
        foreach (var item in tabItems) tabs.Items.Add(item);
        var active = tabItems.Single(x => (long)x.Tag == (creatingMethod ? 0L : methodId));
        active.Content = MethodEditor(detail);
        tabs.SelectedItem = active;
        bool reverting = false;
        tabs.SelectionChanged += async (_, e) =>
        {
            if (e.Source != tabs || reverting || tabs.SelectedItem is not TabItem tab || tab == active) return;
            if (vm.Busy || (vm.Dirty && !Discard()))
            {
                reverting = true;
                tabs.SelectedItem = active;
                reverting = false;
                return;
            }
            methodId = (long)tab.Tag;
            copyingMethod = null;
            creatingMethod = methodId == 0;
            await vm.Execute(() => Navigate(Screen.Methods, false));
        };
        return WithHeader(toolbar, tabs);
    }

    private UIElement MethodEditor(MethodDetails? detail)
    {
        bool readOnly = !creatingMethod && detail?.Method.Archived == true;
        var rules = detail?.Rules;
        var panel = Stack();
        panel.Margin = new Thickness(9);
        var methodName = Entry("نام روش", detail is null ? "" : creatingMethod ? detail.Method.Name + " (کپی)" : detail.Method.Name, !readOnly, 270);
        methodName.IsReadOnly = readOnly;
        panel.Children.Add(Toolbar(Field("نام روش", methodName),
            Secondary(creatingMethod ? "نسخه اول" : $"نسخه {Num(detail!.Method.Version)}")));

        var commission = new ObservableCollection<LevelEdit>(rules?.Commission.Select(x => new LevelEdit
        {
            Name = x.Name, IsStandard = x.Name == FinancialLimits.Standard, Threshold = Num(x.SalesMultiplier),
            Multiplier = Num(x.CommissionMultiplier), Supervisor = Num(x.SupervisorMultiplier)
        }) ?? [new LevelEdit { Name = FinancialLimits.Standard, IsStandard = true, Threshold = "۱۰۰", Multiplier = "۱۰۰" }]);
        var retail = RewardEdits(rules?.Retail);
        var wholesale = RewardEdits(rules?.Wholesale);
        var levels = RuleEditor(panel, "پورسانت دوره", commission, readOnly,
            ("نام سطح", nameof(LevelEdit.Name)), ("ضریب مبلغ سطح ٪", nameof(LevelEdit.Threshold)),
            ("ضریب پورسانت سطح ٪", nameof(LevelEdit.Multiplier)), ("ضریب مسئول فروش ٪", nameof(LevelEdit.Supervisor)));
        var retailGrid = RuleEditor(panel, "پاداش جذب و فعال‌سازی خرده‌فروش", retail, readOnly,
            ("نام سطح", nameof(LevelEdit.Name)), ("حداقل تعداد", nameof(LevelEdit.Threshold)), ("ضریب پاداش ٪", nameof(LevelEdit.Multiplier)));
        var wholesaleGrid = RuleEditor(panel, "پاداش جذب و فعال‌سازی عمده‌فروش", wholesale, readOnly,
            ("نام سطح", nameof(LevelEdit.Name)), ("حداقل تعداد", nameof(LevelEdit.Threshold)), ("ضریب پاداش ٪", nameof(LevelEdit.Multiplier)));
        var editors = new[] { levels, retailGrid, wholesaleGrid };
        EnableRuleTabNavigation(editors.Select(editor => editor.Grid).ToArray());
        if (!readOnly)
        {
            savePage = async () =>
            {
                foreach (var editor in editors) editor.ClearValidation();
                foreach (var editor in editors)
                    if (!editor.Validate()) return;
                var configuration = new MethodRules(commission.Select(x => new CommissionRule(x.Name,
                    ParseEdit(x.Threshold, "ضریب مبلغ"), ParseEdit(x.Multiplier, "ضریب پورسانت"),
                    ParseEdit(x.Supervisor, "ضریب مسئول فروش"))).ToArray(), RewardRules(retail), RewardRules(wholesale));
                methodId = await vm.Store.SaveMethod(creatingMethod ? 0 : detail!.Method.Id, methodName.Text, configuration, detail?.Method.VersionId ?? 0);
                creatingMethod = false;
                copyingMethod = null;
                vm.Persisted("نسخه روش پورسانت ذخیره شد.");
                await Navigate(Screen.Methods, false);
            };
            panel.Children.Add(Toolbar(Action("ذخیره نسخه روش", savePage, true)));
        }
        return Scroller(panel);
    }

    private (DataGrid Grid, Func<bool> Validate, Action ClearValidation) RuleEditor(StackPanel panel, string title,
        ObservableCollection<LevelEdit> rows, bool readOnly,
        params (string Label, string Property)[] columns)
    {
        var stack = Stack();
        var grid = Table(rows, columns);
        grid.IsReadOnly = readOnly;
        StyleRuleGrid(grid, readOnly);
        var validation = Text("", 13);
        validation.SetResourceReference(TextBlock.ForegroundProperty, "SystemFillColorCriticalBrush");
        validation.Visibility = Visibility.Collapsed;
        bool IsCount(DataGridColumn column) => columns.Length == 3 && column.DisplayIndex == 1;
        grid.PreparingCellForEdit += (_, e) =>
        {
            if (e.EditingElement is not TextBox box) return;
            if (e.Column.DisplayIndex > 0) NumericEntry.Attach(box, fraction: !IsCount(e.Column));
            box.TextChanged += (_, _) => vm.Editing();
        };
        grid.CellEditEnding += (_, _) => validation.Visibility = Visibility.Collapsed;

        static bool ValidNumber(string input, bool count) => NumericInput.TryParse(input, out var value) && value >= 0
            && (count ? value <= int.MaxValue && decimal.Truncate(value) == value
                : value <= FinancialLimits.MaxPercentage && decimal.Truncate(value * FinancialLimits.RateScale) == value * FinancialLimits.RateScale);
        grid.MinHeight = 82;
        grid.Height = Math.Clamp(rows.Count * 34 + 50, 84, 276);
        grid.BeginningEdit += (_, e) =>
        {
            if (!CanEditCell(grid, e.Row.Item, e.Column)) e.Cancel = true;
        };
        rows.CollectionChanged += (_, _) => grid.Height = Math.Clamp(rows.Count * 34 + 50, 84, 276);
        stack.Children.Add(Text(title, 15, true));
        if (!readOnly)
        {
            stack.Children.Add(Toolbar(Action("افزودن سطح", () =>
            {
                if (!CommitGrid(grid)) return;
                var row = new LevelEdit();
                rows.Add(row);
                validation.Visibility = Visibility.Collapsed;
                SelectRuleCell(grid, row, grid.Columns[0]);
                vm.Editing();
            }), Action("حذف سطح", () =>
            {
                if (grid.CurrentCell.Item is not LevelEdit item || !CommitGrid(grid)) return;
                if (item.IsStandard) throw new BusinessException("سطح استاندارد قابل حذف نیست.");
                int index = rows.IndexOf(item);
                if (index < 0) return;
                rows.RemoveAt(index);
                validation.Visibility = Visibility.Collapsed;
                if (rows.Count > 0) SelectRuleCell(grid, rows[Math.Min(index, rows.Count - 1)], grid.Columns[0]);
                vm.Editing();
            }), Action("بالا", () => Move(-1)), Action("پایین", () => Move(1))));
        }
        stack.Children.Add(grid);
        stack.Children.Add(validation);
        panel.Children.Add(Surface(stack));
        return (grid, Validate, () => validation.Visibility = Visibility.Collapsed);

        void Move(int direction)
        {
            if (grid.CurrentCell.Item is not LevelEdit item || !CommitGrid(grid)) return;
            int index = rows.IndexOf(item);
            int next = index + direction;
            if (index < 0 || next < 0 || next >= rows.Count) return;
            rows.Move(index, next);
            validation.Visibility = Visibility.Collapsed;
            SelectRuleCell(grid, item, grid.Columns[0]);
            vm.Editing();
        }

        bool Validate()
        {
            if (!CommitGrid(grid))
                return Reject("ویرایش جدول را کامل کنید یا برای لغو ویرایش Escape را بزنید.");
            foreach (var row in rows)
            {
                string[] values = [row.Name, row.Threshold, row.Multiplier, row.Supervisor];
                for (int i = 0; i < columns.Length; i++)
                {
                    var column = grid.Columns[i];
                    if (i == 0 ? !string.IsNullOrWhiteSpace(values[i]) : ValidNumber(values[i], IsCount(column))) continue;
                    SelectRuleCell(grid, row, column);
                    return Reject($"در ردیف {Num(rows.IndexOf(row) + 1)}، مقدار «{column.Header}» را کامل و اصلاح کنید.");
                }
            }
            return true;
        }

        bool Reject(string message)
        {
            validation.Text = message;
            validation.Visibility = Visibility.Visible;
            validation.BringIntoView();
            return false;
        }
    }

    private static ObservableCollection<LevelEdit> RewardEdits(IReadOnlyList<RewardRule>? rules) =>
        new(rules?.Select(x => new LevelEdit { Name = x.Name, IsStandard = x.Name == FinancialLimits.Standard,
                Threshold = Num(x.MinimumCount), Multiplier = Num(x.Multiplier) })
            ?? [new LevelEdit { Name = FinancialLimits.Standard, IsStandard = true, Multiplier = "۱۰۰" }]);

    private decimal ParseEdit(string input, string label) => ReadNumber(input, label);
    private RewardRule[] RewardRules(IEnumerable<LevelEdit> rows) => rows.Select(x =>
        new RewardRule(x.Name, (int)Whole(Entry("حداقل تعداد", x.Threshold, false), int.MaxValue), ParseEdit(x.Multiplier, "ضریب پاداش"))).ToArray();

    private sealed class LevelEdit
    {
        public string Name { get; set; } = "";
        public bool IsStandard { get; init; }
        public string Threshold { get; set; } = "";
        public string Multiplier { get; set; } = "";
        public string Supervisor { get; set; } = "";
    }
}
