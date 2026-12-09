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
#if INTERNATIONAL_EDITION
    private CurrencyDefinition? newMethodCurrency;
#endif
    private IReadOnlyList<MethodComponent> initialComponents = [];

    private async Task<UIElement> Methods()
    {
        var methods = await vm.Store.Methods();
        if (methods.Count == 0 && !creatingMethod) return WithHeader(Toolbar(Action(EditionText.Get("AddMethod"), NewMethod, true)), Secondary(EditionText.Get("AddACommissionMethodToGetStarted")));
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

        var toolbar = Toolbar(Action(EditionText.Get("AddMethod"), NewMethod, true));
        if (detail is not null && !creatingMethod)
        {
            toolbar.Children.Add(Action(EditionText.Get("DuplicateMethod"), async () =>
            {
                if (vm.Dirty && !Discard()) return;
                creatingMethod = true;
                copyingMethod = detail;
                await Navigate(Screen.Methods, false);
            }));
            if (!detail.Method.Archived)
                toolbar.Children.Add(Action(EditionText.Get("ArchiveMethod"), async () =>
                {
                    if (!Confirm(EditionText.Get("ArchiveTheSelectedMethod"))) return;
                    await vm.Store.ArchiveMethod(detail.Method.Id);
                    vm.Persisted(EditionText.Get("MethodArchived"));
                    await Navigate(Screen.Methods, false);
                }));
            toolbar.Children.Add(Action(EditionText.Get("DeleteUnusedMethod"), async () =>
            {
                if (!Confirm(EditionText.Get("PermanentlyDeleteTheSelectedMethod"))) return;
                await vm.Store.DeleteMethod(detail.Method.Id);
                vm.Persisted(EditionText.Get("MethodDeleted"));
                await Navigate(Screen.Methods, false);
            }));
        }

        var tabs = new TabControl();
        var tabItems = methods.Select(x => new TabItem { Header = x.Label, Tag = x.Id }).ToList();
        if (creatingMethod) tabItems.Add(new TabItem { Header = EditionText.Get("AddMethod"), Tag = 0L });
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
#if INTERNATIONAL_EDITION
        var currency = detail?.Method.Currency ?? newMethodCurrency ?? vm.Currencies.Default!;
#endif
        var panel = Stack();
        panel.Margin = new Thickness(9);
        var methodName = Entry(EditionText.Get("MethodName"), detail is null ? newMethodName : creatingMethod ? detail.Method.Name + EditionText.Get("Copy") : detail.Method.Name, !readOnly, 270);
        methodName.IsReadOnly = readOnly;
        panel.Children.Add(Toolbar(Field(EditionText.Get("MethodName"), methodName),
#if INTERNATIONAL_EDITION
            Secondary(creatingMethod ? $"Version 1 · {currency.Label}" : $"Version {Num(detail!.Method.Version)} · {currency.Label}")));
#else
            Secondary(creatingMethod ? "نسخه اول" : $"نسخه {Num(detail!.Method.Version)}")));
#endif

        var list = Stack();
        var edits = new List<ComponentEditor>();
        if (!readOnly)
        {
            var kind = Choice(Enum.GetValues<ComponentType>(), MethodComponent.Label, ComponentType.PeriodCommission);
            panel.Children.Add(Toolbar(Field(EditionText.Get("ComponentType"), kind), Action(EditionText.Get("AddComponent"), () =>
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
#if INTERNATIONAL_EDITION
                var configuration = MethodRules.Configured(edits.Select(item => ReadComponent(item, currency)).ToArray());
                methodId = await vm.Store.SaveMethod(creatingMethod ? 0 : detail!.Method.Id, methodName.Text, configuration, detail?.Method.VersionId ?? 0, currency);
#else
                var configuration = MethodRules.Configured(edits.Select(ReadComponent).ToArray());
                methodId = await vm.Store.SaveMethod(creatingMethod ? 0 : detail!.Method.Id, methodName.Text, configuration, detail?.Method.VersionId ?? 0);
#endif
                creatingMethod = false;
                copyingMethod = null;
                initialComponents = [];
                vm.Persisted(EditionText.Get("CommissionMethodVersionSaved"));
                await Navigate(Screen.Methods, false);
            };
            panel.Children.Add(Toolbar(Action(EditionText.Get("SaveMethodVersion"), savePage, true)));
        }
        return Scroller(panel);

        void Add(MethodComponent component, bool expanded)
        {
            var content = Stack();
            var display = Entry(EditionText.Get("ComponentDisplayName"), component.DisplayName, !readOnly, 310);
            display.IsReadOnly = readOnly;
            var container = new Expander { Header = component.DisplayName, Content = content, IsExpanded = expanded, Margin = new Thickness(0, 4, 0, 4) };
            display.TextChanged += (_, _) => container.Header = display.Text;
            var controls = Toolbar(Field(EditionText.Get("ComponentDisplayName"), display), Secondary(MethodComponent.Label(component.Type)));
            content.Children.Add(controls);
            var rows = component.Type switch
            {
                ComponentType.PeriodCommission => new ObservableCollection<LevelEdit>(component.Commission.Count == 0
                    ? [new LevelEdit { Name = FinancialLimits.Standard, IsStandard = true, Threshold = EditionText.Get("100"), Multiplier = EditionText.Get("100") }]
                    : component.Commission.Select(x => new LevelEdit
                {
                    Name = x.Name, IsStandard = x.Name == FinancialLimits.Standard, Threshold = Num(x.SalesMultiplier),
                    Multiplier = Num(x.CommissionMultiplier), Supervisor = Num(x.SupervisorMultiplier)
                })),
                ComponentType.ProductSales => new ObservableCollection<LevelEdit>(component.Products.Select(x => new LevelEdit
                {
#if INTERNATIONAL_EDITION
                    Name = x.Name, Threshold = Num(x.MinimumQuantity), Multiplier = currency.Number(x.Reward)
#else
                    Name = x.Name, Threshold = Num(x.MinimumQuantity), Multiplier = Num(x.Reward)
#endif
                })),
                _ => RewardEdits(component.Recruitment.Count == 0 ? null : component.Recruitment)
            };
            var columns = component.Type switch
            {
                ComponentType.PeriodCommission => new[] { (EditionText.Get("TierName"), nameof(LevelEdit.Name)), (EditionText.Get("SalesTargetMultiplier"), nameof(LevelEdit.Threshold)),
                    (EditionText.Get("CommissionMultiplier"), nameof(LevelEdit.Multiplier)), (EditionText.Get("SupervisorMultiplier"), nameof(LevelEdit.Supervisor)) },
                ComponentType.ProductSales => [(EditionText.Get("TierName"), nameof(LevelEdit.Name)), (EditionText.Get("MinimumUnitsSold"), nameof(LevelEdit.Threshold)),
#if INTERNATIONAL_EDITION
                    ($"Fixed reward amount ({currency.Code})", nameof(LevelEdit.Multiplier))],
#else
                    ("مبلغ ثابت پاداش (ریال)", nameof(LevelEdit.Multiplier))],
#endif
                _ => [(EditionText.Get("TierName"), nameof(LevelEdit.Name)), (EditionText.Get("MinimumCount"), nameof(LevelEdit.Threshold)), (EditionText.Get("RewardMultiplier"), nameof(LevelEdit.Multiplier))]
            };
#if INTERNATIONAL_EDITION
            var table = RuleEditor(content, rows, readOnly, component.Type, currency, columns);
#else
            var table = RuleEditor(content, rows, readOnly, component.Type, columns);
#endif
            var item = new ComponentEditor(component, display, container, rows, table.Validate, table.ClearValidation);
            edits.Add(item);
            list.Children.Add(container);
            EnableRuleTabNavigation([table.Grid]);
            if (readOnly) return;
            controls.Children.Add(Action(EditionText.Get("DuplicateComponent"), () =>
            {
                if (!table.Validate()) return;
#if INTERNATIONAL_EDITION
                var copy = ReadComponent(item, currency);
#else
                var copy = ReadComponent(item);
#endif
                Add(copy with { Id = Guid.NewGuid().ToString("N"), DisplayName = copy.DisplayName + EditionText.Get("Copy") }, true);
                vm.Editing();
            }));
            controls.Children.Add(Action(EditionText.Get("DeleteComponent"), () =>
            {
                if (!Confirm($"{EditionText.Get("Remove")}{display.Text}{EditionText.Get("FromThisVersion")}")) return;
                edits.Remove(item);
                list.Children.Remove(container);
                vm.Editing();
            }));
            controls.Children.Add(Action(EditionText.Get("MoveComponentUp"), () => Move(-1)));
            controls.Children.Add(Action(EditionText.Get("MoveComponentDown"), () => Move(1)));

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

#if INTERNATIONAL_EDITION
    private MethodComponent ReadComponent(ComponentEditor editor, CurrencyDefinition currency)
#else
    private MethodComponent ReadComponent(ComponentEditor editor)
#endif
    {
        var component = editor.Component with { DisplayName = editor.Name.Text };
        return component.Type switch
        {
            ComponentType.PeriodCommission => component with
            {
                Commission = editor.Rows.Select(x => new CommissionRule(x.Name, ParseEdit(x.Threshold, EditionText.Get("SalesTargetMultiplier_4fc53571")),
                    ParseEdit(x.Multiplier, EditionText.Get("CommissionMultiplier_cd14d6ce")), ParseEdit(x.Supervisor, EditionText.Get("SupervisorMultiplier_6f4479b3")))).ToArray()
            },
            ComponentType.ProductSales => component with
            {
                Products = editor.Rows.Select(x => new ProductLevel(x.Name, (int)ParseEdit(x.Threshold, EditionText.Get("MinimumUnitsSold")),
#if INTERNATIONAL_EDITION
                    Minor(currency, x.Multiplier))).ToArray()
#else
                    (long)ParseEdit(x.Multiplier, "مبلغ ثابت پاداش"))).ToArray()
#endif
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
            Title = EditionText.Get("CreateACommissionMethod"), Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner,
#if INTERNATIONAL_EDITION
            FlowDirection = FlowDirection.LeftToRight, SizeToContent = SizeToContent.Height, Width = 560,
#else
            FlowDirection = FlowDirection.RightToLeft, SizeToContent = SizeToContent.Height, Width = 560,
#endif
            ResizeMode = ResizeMode.NoResize, FontFamily = FontFamily, ShowInTaskbar = false
        };
        dialog.SetResourceReference(BackgroundProperty, "ApplicationBackgroundBrush");
        dialog.SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");
        var panel = Stack();
        panel.Margin = new Thickness(18);
        var name = Entry(EditionText.Get("MethodName"), "", false, 350);
        panel.Children.Add(Field(EditionText.Get("MethodName"), name));
#if INTERNATIONAL_EDITION
        var knownCurrencies = vm.Currencies.Options;
        var picker = Choice(knownCurrencies.Select(x => x.Code), code => knownCurrencies.Single(x => x.Code == code).Label,
            vm.Currencies.Default!.Code);
        panel.Children.Add(Field("Method currency", picker));
#endif
        var fields = Enum.GetValues<ComponentType>().Select(type =>
            (Type: type, Box: NumberEntry(MethodComponent.Label(type), type == ComponentType.ProductSales ? EditionText.Get("0") : EditionText.Get("1"), track: false))).ToArray();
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
            ? $"{EditionText.Get("Preview")}{Num(quantities.Sum())}{EditionText.Get("Components")}" + string.Join("  ·  ", fields.Zip(quantities)
                .Where(pair => pair.Second > 0).Select(pair => $"{MethodComponent.Label(pair.First.Type)} × {Num(pair.Second)}"))
            : EditionText.Get("EnterNonnegativeWholeNumbers");
        foreach (var field in fields) field.Box.TextChanged += (_, _) => Preview();
        Preview();
        var submit = new Wpf.Ui.Controls.Button { Content = EditionText.Get("CreateMethod"), IsDefault = true };
        submit.Click += (_, _) =>
        {
            if (name.Text.Trim().Length is < 1 or > 120 || !Counts(out var quantities))
            {
                error.Text = EditionText.Get("CheckTheMethodNameAndComponentCounts");
                return;
            }
            newMethodName = name.Text;
#if INTERNATIONAL_EDITION
            newMethodCurrency = knownCurrencies.Single(x => x.Code == Selected<string>(picker));
#endif
            initialComponents = fields.SelectMany((field, i) => Enumerable.Range(1, quantities[i]).Select(n =>
                MethodComponent.Create(field.Type, quantities[i] > 1 ? $"{MethodComponent.Label(field.Type)} {Num(n)}" : null))).ToArray();
            dialog.DialogResult = true;
        };
        panel.Children.Add(Toolbar(submit, new Wpf.Ui.Controls.Button { Content = EditionText.Get("Cancel"), IsCancel = true }));
        dialog.Content = panel;
        dialog.Loaded += (_, _) => name.Focus();
        return dialog.ShowDialog() == true;
    }


    private (DataGrid Grid, Func<bool> Validate, Action ClearValidation) RuleEditor(StackPanel panel,
#if INTERNATIONAL_EDITION
        ObservableCollection<LevelEdit> rows, bool readOnly, ComponentType type, CurrencyDefinition currency,
#else
        ObservableCollection<LevelEdit> rows, bool readOnly, ComponentType type,
#endif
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
#if INTERNATIONAL_EDITION
            if (e.Column.DisplayIndex > 0) NumericEntry.Attach(box, fraction: !IsCount(e.Column) && (!IsAmount(e.Column) || currency.Decimals > 0));
#else
            if (e.Column.DisplayIndex > 0) NumericEntry.Attach(box, fraction: !(IsCount(e.Column) || IsAmount(e.Column)));
#endif
            box.TextChanged += (_, _) => vm.Editing();
        };
        grid.CellEditEnding += (_, _) => validation.Visibility = Visibility.Collapsed;

#if INTERNATIONAL_EDITION
        bool ValidNumber(string input, DataGridColumn column) => IsAmount(column) ? currency.TryMinor(input, out _) : NumericInput.TryParse(input, out var value) && value >= 0
            && (IsCount(column) ? value <= int.MaxValue && decimal.Truncate(value) == value
#else
        bool ValidNumber(string input, DataGridColumn column) => NumericInput.TryParse(input, out var value) && value >= 0
            && (IsCount(column) || IsAmount(column) ? value <= (IsAmount(column) ? FinancialLimits.MaxInput : int.MaxValue) && decimal.Truncate(value) == value
#endif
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
            stack.Children.Add(Toolbar(Action(EditionText.Get("AddTier"), () =>
            {
                if (!CommitGrid(grid)) return;
                var row = new LevelEdit();
                rows.Add(row);
                validation.Visibility = Visibility.Collapsed;
                SelectRuleCell(grid, row, grid.Columns[0]);
                vm.Editing();
            }), Action(EditionText.Get("DeleteTier"), () =>
            {
                if (grid.CurrentCell.Item is not LevelEdit item || !CommitGrid(grid)) return;
                if (item.IsStandard) throw new BusinessException(EditionText.Get("TheStandardTierCannotBeDeleted"));
                int index = rows.IndexOf(item);
                if (index < 0) return;
                rows.RemoveAt(index);
                validation.Visibility = Visibility.Collapsed;
                if (rows.Count > 0) SelectRuleCell(grid, rows[Math.Min(index, rows.Count - 1)], grid.Columns[0]);
                vm.Editing();
            }), Action(EditionText.Get("MoveUp"), () => Move(-1)), Action(EditionText.Get("MoveDown"), () => Move(1))));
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
                return Reject(EditionText.Get("FinishEditingTheTableOrPressEscapeToCancelTheEdit"));
            foreach (var row in rows)
            {
                string[] values = [row.Name, row.Threshold, row.Multiplier, row.Supervisor];
                for (int i = 0; i < columns.Length; i++)
                {
                    var column = grid.Columns[i];
                    if (i == 0 ? !string.IsNullOrWhiteSpace(values[i]) : ValidNumber(values[i], column)) continue;
                    SelectRuleCell(grid, row, column);
#if INTERNATIONAL_EDITION
                    return Reject($"Enter a valid {column.Header} value in row {Num(rows.IndexOf(row) + 1)}.");
#else
                    return Reject($"در ردیف {Num(rows.IndexOf(row) + 1)}، مقدار «{column.Header}» را کامل و اصلاح کنید.");
#endif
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
            ?? [new LevelEdit { Name = FinancialLimits.Standard, IsStandard = true, Multiplier = EditionText.Get("100") }]);

    private decimal ParseEdit(string input, string label) => ReadNumber(input, label);
    private RewardRule[] RewardRules(IEnumerable<LevelEdit> rows) => rows.Select(x =>
        new RewardRule(x.Name, (int)Whole(Entry(EditionText.Get("MinimumCount"), x.Threshold, false), int.MaxValue), ParseEdit(x.Multiplier, EditionText.Get("RewardMultiplier_695ee5d7")))).ToArray();

    private sealed class LevelEdit
    {
        public string Name { get; set; } = "";
        public bool IsStandard { get; init; }
        public string Threshold { get; set; } = "";
        public string Multiplier { get; set; } = "";
        public string Supervisor { get; set; } = "";
    }
}
