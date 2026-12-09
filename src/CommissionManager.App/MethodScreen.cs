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
    private string newMethodName = "";
    private CurrencyDefinition? newMethodCurrency;
    private IReadOnlyList<MethodComponent> initialComponents = [];

    private async Task<UIElement> Methods()
    {
        var methods = await vm.Store.Methods();
        if (methods.Count == 0 && !creatingMethod) return WithHeader(Toolbar(Action("Add Method", NewMethod, true)), Secondary("Add a commission method to get started."));
        if (!creatingMethod && !methods.Any(m => m.Id == methodId)) methodId = methods.First().Id;
        MethodDetails? detail = creatingMethod ? copyingMethod : await vm.Store.Method(methodId);

        async Task NewMethod()
        {
            if (vm.Dirty && !Discard()) return;
            if (!InitializeMethod()) return;
            creatingMethod = true;
            copyingMethod = null;
            await Navigate(Screen.Methods, false);
            vm.Editing();
        }

        var toolbar = Toolbar(Action("Add Method", NewMethod, true));
        if (detail is not null && !creatingMethod)
        {
            toolbar.Children.Add(Action("Duplicate method", async () =>
            {
                if (vm.Dirty && !Discard()) return;
                creatingMethod = true;
                copyingMethod = detail;
                await Navigate(Screen.Methods, false);
            }));
            if (!detail.Method.Archived)
                toolbar.Children.Add(Action("Archive method", async () =>
                {
                    if (!Confirm("Archive the selected method?")) return;
                    await vm.Store.ArchiveMethod(detail.Method.Id);
                    vm.Persisted("Method archived.");
                    await Navigate(Screen.Methods, false);
                }));
            toolbar.Children.Add(Action("Delete unused method", async () =>
            {
                if (!Confirm("Permanently delete the selected method?")) return;
                await vm.Store.DeleteMethod(detail.Method.Id);
                vm.Persisted("Method deleted.");
                await Navigate(Screen.Methods, false);
            }));
        }

        var tabs = new TabControl();
        var tabItems = methods.Select(x => new TabItem { Header = x.Label, Tag = x.Id }).ToList();
        if (creatingMethod) tabItems.Add(new TabItem { Header = "Add Method", Tag = 0L });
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
        var currency = detail?.Method.Currency ?? newMethodCurrency ?? vm.Currencies.Default!;
        var panel = Stack();
        panel.Margin = new Thickness(9);
        var methodName = Entry("Method name", detail is null ? newMethodName : creatingMethod ? detail.Method.Name + " (Copy)" : detail.Method.Name, !readOnly, 270);
        methodName.IsReadOnly = readOnly;
        panel.Children.Add(Toolbar(Field("Method name", methodName),
            Secondary(creatingMethod ? $"Version 1 · {currency.Label}" : $"Version {Num(detail!.Method.Version)} · {currency.Label}")));

        var list = Stack();
        var edits = new List<ComponentEditor>();
        if (!readOnly)
        {
            var kind = Choice(Enum.GetValues<ComponentType>(), MethodComponent.Label, ComponentType.PeriodCommission);
            panel.Children.Add(Toolbar(Field("Component type", kind), Action("Add component", () =>
            {
                Add(MethodComponent.Create(Selected<ComponentType>(kind)), true);
                vm.Editing();
            })));
        }
        panel.Children.Add(list);
        var current = detail?.Rules.Components ?? initialComponents;
        foreach (var component in current)
            Add(creatingMethod && detail is not null ? component with { Id = Guid.NewGuid().ToString("N") } : component, current.Count <= 4);

        if (!readOnly)
        {
            savePage = async () =>
            {
                foreach (var item in edits) item.ClearValidation();
                foreach (var item in edits)
                {
                    if (item.Validate()) continue;
                    item.Container.IsExpanded = true;
                    item.Container.BringIntoView();
                    return;
                }
                var configuration = MethodRules.Configured(edits.Select(item => ReadComponent(item, currency)).ToArray());
                methodId = await vm.Store.SaveMethod(creatingMethod ? 0 : detail!.Method.Id, methodName.Text, configuration, detail?.Method.VersionId ?? 0, currency);
                creatingMethod = false;
                copyingMethod = null;
                initialComponents = [];
                vm.Persisted("Commission method version saved.");
                await Navigate(Screen.Methods, false);
            };
            panel.Children.Add(Toolbar(Action("Save method version", savePage, true)));
        }
        return Scroller(panel);

        void Add(MethodComponent component, bool expanded)
        {
            var content = Stack();
            var display = Entry("Component display name", component.DisplayName, !readOnly, 310);
            display.IsReadOnly = readOnly;
            var container = new Expander { Header = component.DisplayName, Content = content, IsExpanded = expanded, Margin = new Thickness(0, 4, 0, 4) };
            display.TextChanged += (_, _) => container.Header = display.Text;
            var controls = Toolbar(Field("Component display name", display), Secondary(MethodComponent.Label(component.Type)));
            content.Children.Add(controls);
            var rows = component.Type switch
            {
                ComponentType.PeriodCommission => new ObservableCollection<LevelEdit>(component.Commission.Count == 0
                    ? [new LevelEdit { Name = FinancialLimits.Standard, IsStandard = true, Threshold = "100", Multiplier = "100" }]
                    : component.Commission.Select(x => new LevelEdit
                {
                    Name = x.Name, IsStandard = x.Name == FinancialLimits.Standard, Threshold = Num(x.SalesMultiplier),
                    Multiplier = Num(x.CommissionMultiplier), Supervisor = Num(x.SupervisorMultiplier)
                })),
                ComponentType.ProductSales => new ObservableCollection<LevelEdit>(component.Products.Select(x => new LevelEdit
                {
                    Name = x.Name, Threshold = Num(x.MinimumQuantity), Multiplier = currency.Number(x.Reward)
                })),
                _ => RewardEdits(component.Recruitment.Count == 0 ? null : component.Recruitment)
            };
            var columns = component.Type switch
            {
                ComponentType.PeriodCommission => new[] { ("Tier name", nameof(LevelEdit.Name)), ("Sales target multiplier (%)", nameof(LevelEdit.Threshold)),
                    ("Commission multiplier (%)", nameof(LevelEdit.Multiplier)), ("Supervisor multiplier (%)", nameof(LevelEdit.Supervisor)) },
                ComponentType.ProductSales => [("Tier name", nameof(LevelEdit.Name)), ("Minimum units sold", nameof(LevelEdit.Threshold)),
                    ($"Fixed reward amount ({currency.Code})", nameof(LevelEdit.Multiplier))],
                _ => [("Tier name", nameof(LevelEdit.Name)), ("Minimum count", nameof(LevelEdit.Threshold)), ("Reward multiplier (%)", nameof(LevelEdit.Multiplier))]
            };
            var table = RuleEditor(content, rows, readOnly, component.Type, currency, columns);
            var item = new ComponentEditor(component, display, container, rows, table.Validate, table.ClearValidation);
            edits.Add(item);
            list.Children.Add(container);
            EnableRuleTabNavigation([table.Grid]);
            if (readOnly) return;
            controls.Children.Add(Action("Duplicate component", () =>
            {
                if (!table.Validate()) return;
                var copy = ReadComponent(item, currency);
                Add(copy with { Id = Guid.NewGuid().ToString("N"), DisplayName = copy.DisplayName + " (Copy)" }, true);
                vm.Editing();
            }));
            controls.Children.Add(Action("Delete component", () =>
            {
                if (!Confirm($"Remove {display.Text} from this version?")) return;
                edits.Remove(item);
                list.Children.Remove(container);
                vm.Editing();
            }));
            controls.Children.Add(Action("Move component up", () => Move(-1)));
            controls.Children.Add(Action("Move component down", () => Move(1)));

            void Move(int direction)
            {
                if (!CommitGrid(table.Grid)) return;
                int index = edits.IndexOf(item) + direction;
                if (index < 0 || index >= edits.Count) return;
                edits.Remove(item);
                edits.Insert(index, item);
                list.Children.Remove(container);
                list.Children.Insert(index, container);
                vm.Editing();
            }
        }
    }

    private MethodComponent ReadComponent(ComponentEditor editor, CurrencyDefinition currency)
    {
        var component = editor.Component with { DisplayName = editor.Name.Text };
        return component.Type switch
        {
            ComponentType.PeriodCommission => component with
            {
                Commission = editor.Rows.Select(x => new CommissionRule(x.Name, ParseEdit(x.Threshold, "Sales target multiplier"),
                    ParseEdit(x.Multiplier, "Commission multiplier"), ParseEdit(x.Supervisor, "Supervisor multiplier"))).ToArray()
            },
            ComponentType.ProductSales => component with
            {
                Products = editor.Rows.Select(x => new ProductLevel(x.Name, (int)ParseEdit(x.Threshold, "Minimum units sold"),
                    Minor(currency, x.Multiplier))).ToArray()
            },
            _ => component with { Recruitment = RewardRules(editor.Rows) }
        };
    }

    private sealed record ComponentEditor(MethodComponent Component, TextBox Name, Expander Container,
        ObservableCollection<LevelEdit> Rows, Func<bool> Validate, Action ClearValidation);

    private bool InitializeMethod()
    {
        var dialog = new Window
        {
            Title = "Create a commission method", Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FlowDirection = FlowDirection.LeftToRight, SizeToContent = SizeToContent.Height, Width = 560,
            ResizeMode = ResizeMode.NoResize, FontFamily = FontFamily, ShowInTaskbar = false
        };
        dialog.SetResourceReference(BackgroundProperty, "ApplicationBackgroundBrush");
        dialog.SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");
        var panel = Stack();
        panel.Margin = new Thickness(18);
        var name = Entry("Method name", "", false, 350);
        panel.Children.Add(Field("Method name", name));
        var knownCurrencies = vm.Currencies.Options;
        var picker = Choice(knownCurrencies.Select(x => x.Code), code => knownCurrencies.Single(x => x.Code == code).Label,
            vm.Currencies.Default!.Code);
        panel.Children.Add(Field("Method currency", picker));
        var fields = Enum.GetValues<ComponentType>().Select(type =>
            (Type: type, Box: NumberEntry(MethodComponent.Label(type), type == ComponentType.ProductSales ? "0" : "1", track: false))).ToArray();
        foreach (var field in fields) panel.Children.Add(Field(MethodComponent.Label(field.Type), field.Box));
        var preview = Secondary("");
        var error = Text("", 13);
        error.SetResourceReference(TextBlock.ForegroundProperty, "SystemFillColorCriticalBrush");
        panel.Children.Add(preview);
        panel.Children.Add(error);
        bool Counts(out int[] quantities)
        {
            quantities = new int[fields.Length];
            for (int i = 0; i < fields.Length; i++)
            {
                if (!NumericInput.TryParse(fields[i].Box.Text, out decimal count) || count < 0
                    || count > int.MaxValue || count != decimal.Truncate(count)) return false;
                quantities[i] = (int)count;
            }
            return quantities.Sum(x => (long)x) <= int.MaxValue;
        }
        void Preview() => preview.Text = Counts(out var quantities)
            ? $"Preview · {Num(quantities.Sum())} components\n" + string.Join("  ·  ", fields.Zip(quantities)
                .Where(pair => pair.Second > 0).Select(pair => $"{MethodComponent.Label(pair.First.Type)} × {Num(pair.Second)}"))
            : "Enter nonnegative whole numbers.";
        foreach (var field in fields) field.Box.TextChanged += (_, _) => Preview();
        Preview();
        var submit = new Wpf.Ui.Controls.Button { Content = "Create method", IsDefault = true };
        submit.Click += (_, _) =>
        {
            if (name.Text.Trim().Length is < 1 or > 120 || !Counts(out var quantities))
            {
                error.Text = "Check the method name and component counts.";
                return;
            }
            newMethodName = name.Text;
            newMethodCurrency = knownCurrencies.Single(x => x.Code == Selected<string>(picker));
            initialComponents = fields.SelectMany((field, i) => Enumerable.Range(1, quantities[i]).Select(n =>
                MethodComponent.Create(field.Type, quantities[i] > 1 ? $"{MethodComponent.Label(field.Type)} {Num(n)}" : null))).ToArray();
            dialog.DialogResult = true;
        };
        panel.Children.Add(Toolbar(submit, new Wpf.Ui.Controls.Button { Content = "Cancel", IsCancel = true }));
        dialog.Content = panel;
        dialog.Loaded += (_, _) => name.Focus();
        return dialog.ShowDialog() == true;
    }


    private (DataGrid Grid, Func<bool> Validate, Action ClearValidation) RuleEditor(StackPanel panel,
        ObservableCollection<LevelEdit> rows, bool readOnly, ComponentType type, CurrencyDefinition currency,
        params (string Label, string Property)[] columns)
    {
        var stack = Stack();
        var grid = Table(rows, columns);
        grid.IsReadOnly = readOnly;
        StyleRuleGrid(grid, readOnly);
        var validation = Text("", 13);
        validation.SetResourceReference(TextBlock.ForegroundProperty, "SystemFillColorCriticalBrush");
        validation.Visibility = Visibility.Collapsed;
        bool IsCount(DataGridColumn column) => type != ComponentType.PeriodCommission && column.DisplayIndex == 1;
        bool IsAmount(DataGridColumn column) => type == ComponentType.ProductSales && column.DisplayIndex == 2;
        grid.PreparingCellForEdit += (_, e) =>
        {
            if (e.EditingElement is not TextBox box) return;
            if (e.Column.DisplayIndex > 0) NumericEntry.Attach(box, fraction: !IsCount(e.Column) && (!IsAmount(e.Column) || currency.Decimals > 0));
            box.TextChanged += (_, _) => vm.Editing();
        };
        grid.CellEditEnding += (_, _) => validation.Visibility = Visibility.Collapsed;

        bool ValidNumber(string input, DataGridColumn column) => IsAmount(column) ? currency.TryMinor(input, out _) : NumericInput.TryParse(input, out var value) && value >= 0
            && (IsCount(column) ? value <= int.MaxValue && decimal.Truncate(value) == value
                : value <= FinancialLimits.MaxPercentage && decimal.Truncate(value * FinancialLimits.RateScale) == value * FinancialLimits.RateScale);
        grid.MinHeight = 82;
        grid.Height = Math.Clamp(rows.Count * 34 + 50, 84, 276);
        grid.BeginningEdit += (_, e) =>
        {
            if (!CanEditCell(grid, e.Row.Item, e.Column)) e.Cancel = true;
        };
        rows.CollectionChanged += (_, _) => grid.Height = Math.Clamp(rows.Count * 34 + 50, 84, 276);

        if (!readOnly)
        {
            stack.Children.Add(Toolbar(Action("Add Tier", () =>
            {
                if (!CommitGrid(grid)) return;
                var row = new LevelEdit();
                rows.Add(row);
                validation.Visibility = Visibility.Collapsed;
                SelectRuleCell(grid, row, grid.Columns[0]);
                vm.Editing();
            }), Action("Delete tier", () =>
            {
                if (grid.CurrentCell.Item is not LevelEdit item || !CommitGrid(grid)) return;
                if (item.IsStandard) throw new BusinessException("The standard tier cannot be deleted.");
                int index = rows.IndexOf(item);
                if (index < 0) return;
                rows.RemoveAt(index);
                validation.Visibility = Visibility.Collapsed;
                if (rows.Count > 0) SelectRuleCell(grid, rows[Math.Min(index, rows.Count - 1)], grid.Columns[0]);
                vm.Editing();
            }), Action("Move up", () => Move(-1)), Action("Move down", () => Move(1))));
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
                return Reject("Finish editing the table or press Escape to cancel the edit.");
            foreach (var row in rows)
            {
                string[] values = [row.Name, row.Threshold, row.Multiplier, row.Supervisor];
                for (int i = 0; i < columns.Length; i++)
                {
                    var column = grid.Columns[i];
                    if (i == 0 ? !string.IsNullOrWhiteSpace(values[i]) : ValidNumber(values[i], column)) continue;
                    SelectRuleCell(grid, row, column);
                    return Reject($"Enter a valid {column.Header} value in row {Num(rows.IndexOf(row) + 1)}.");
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
            ?? [new LevelEdit { Name = FinancialLimits.Standard, IsStandard = true, Multiplier = "100" }]);

    private decimal ParseEdit(string input, string label) => ReadNumber(input, label);
    private RewardRule[] RewardRules(IEnumerable<LevelEdit> rows) => rows.Select(x =>
        new RewardRule(x.Name, (int)Whole(Entry("Minimum count", x.Threshold, false), int.MaxValue), ParseEdit(x.Multiplier, "Reward multiplier"))).ToArray();

    private sealed class LevelEdit
    {
        public string Name { get; set; } = "";
        public bool IsStandard { get; init; }
        public string Threshold { get; set; } = "";
        public string Multiplier { get; set; } = "";
        public string Supervisor { get; set; } = "";
    }
}
