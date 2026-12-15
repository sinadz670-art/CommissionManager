using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using CommissionManager.Application;
using CommissionManager.Domain;

namespace CommissionManager.App;

public partial class MainWindow
{
    private HashSet<string>? expandedAfterSave;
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
        panel.Margin = new Thickness(4, 8, 12, 10);
        panel.MaxWidth = 1150;
        var scroll = Scroller(panel);
        var navigation = Toolbar();
        var jump = new ComboBox { Width = 225, MinHeight = 37, FontSize = 14, Margin = new Thickness(0,0,8,7) };
        NavigationLabel(jump, EditionText.Get("JumpCard"));
        navigation.Children.Add(jump);
        var methodName = Entry(EditionText.Get("MethodName"), detail is null ? newMethodName : creatingMethod ? detail.Method.Name + EditionText.Get("Copy") : detail.Method.Name, !readOnly, 270);
        methodName.IsReadOnly = readOnly;
        var methodFields = Toolbar(Field(EditionText.Get("MethodName"), methodName),
#if INTERNATIONAL_EDITION
            Secondary(creatingMethod ? $"Version 1 · {currency.Label}" : $"Version {Num(detail!.Method.Version)} · {currency.Label}"));
#else
            Secondary(creatingMethod ? "نسخه اول" : $"نسخه {Num(detail!.Method.Version)}"));
#endif

        var list = Stack();
        var edits = new List<ComponentEditor>();
        bool initializing = true;
        void RefreshIndex()
        {
            jump.Items.Clear();
            jump.Items.Add(EditionText.Get("JumpCard") + "  ·  " + Num(edits.Count));
            for (int i = 0; i < edits.Count; i++)
            {
                var item = edits[i];
                item.Number.Text = Num(i + 1);
                jump.Items.Add($"{item.Number.Text}   {item.Name.Text}");
            }
            jump.SelectedIndex = 0;
        }
        void Reveal(Expander card)
        {
            card.IsExpanded = true;
            scroll.UpdateLayout();
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset + card.TranslatePoint(new Point(), scroll).Y - 4);
        }
        jump.SelectionChanged += (_, _) =>
        {
            if (jump.SelectedIndex <= 0) return;
            var target = edits[jump.SelectedIndex - 1];
            jump.SelectedIndex = 0;
            Reveal(target.Container);
        };
        foreach (var expand in new[] { true, false })
        {
            string label = EditionText.Get(expand ? "OpenCards" : "CloseCards");
            var button = Action(label, () =>
            {
                var anchor = edits.FirstOrDefault(x => x.Container.TranslatePoint(new Point(), scroll).Y + x.Container.ActualHeight > 0);
                double y = anchor?.Container.TranslatePoint(new Point(), scroll).Y ?? 0;
                foreach (var item in edits) item.Container.IsExpanded = expand;
                if (anchor is null) return;
                scroll.UpdateLayout();
                scroll.ScrollToVerticalOffset(scroll.VerticalOffset + anchor.Container.TranslatePoint(new Point(), scroll).Y - Math.Max(0,y));
            });
            navigation.Children.Add(button);
        }
        methodFields.Children[1].SetValue(MarginProperty, new Thickness(0,0,20,0));
        panel.Children.Add(methodFields);
        if (!readOnly)
        {
            var kind = Choice(Enum.GetValues<ComponentType>(), MethodComponent.Label, ComponentType.PeriodCommission);
            kind.Width = 256;
            methodFields.Children.Add(Field(EditionText.Get("ComponentType"), kind));
            methodFields.Children.Add(Action(EditionText.Get("AddComponent"), () =>
            {
                Add(MethodComponent.CreateForConfiguration(Selected<ComponentType>(kind)), true);
                vm.Editing();
            }));
        }
        panel.Children.Add(list);
        var current = detail?.Rules.Components ?? initialComponents;
        var restore = expandedAfterSave;
        expandedAfterSave = null;
        foreach (var component in current)
            Add(creatingMethod && detail is not null ? component.CopyForConfiguration(component.DisplayName) : component, restore?.Contains(component.Id) ?? current.Count <= 4);
        initializing = false;
        RefreshIndex();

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
                expandedAfterSave = edits.Where(x => x.Container.IsExpanded).Select(x => x.Component.Id).ToHashSet();
                creatingMethod = false;
                copyingMethod = null;
                initialComponents = [];
                vm.Persisted(EditionText.Get("CommissionMethodVersionSaved"));
                await Navigate(Screen.Methods, false);
            };
            navigation.Children.Add(Action(EditionText.Get("SaveMethodVersion"), savePage, true));
        }
        navigation.Margin = new Thickness(4, 9, 0, 2);
        return WithHeader(navigation, scroll);

        void Add(MethodComponent component, bool expanded, int? position = null, IReadOnlyList<ProductLevel>? previousTiers = null)
        {
            var content = Stack();
            var display = Entry(EditionText.Get("ComponentDisplayName"), component.DisplayName, !readOnly, 216);
            display.IsReadOnly = readOnly;
            var number = Text("", 15, true);
            var title = Text(display.Text, 20, true);
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            number.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            title.ToolTip = display.Text;
            title.TextWrapping = TextWrapping.NoWrap;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            var summary = Secondary("");
            var labels = Stack();
            labels.Children.Add(title);
            labels.Children.Add(summary);
            var header = new DockPanel();
            number.Margin = new Thickness(0,0,10,0);
            header.Children.Add(number);
            var glyph = Text(component.Type switch
            {
                ComponentType.PeriodCommission => "\uE9D2",
                ComponentType.RetailRecruitmentReward => "\uE77B",
                ComponentType.WholesaleRecruitmentReward => "\uE716",
                _ => "\uE7BF"
            }, 18);
            glyph.FontFamily = new FontFamily("Segoe MDL2 Assets");
            glyph.Margin = new Thickness(0,0,12,0);
            glyph.SetResourceReference(ForegroundProperty, "AccentTextFillColorPrimaryBrush");
            header.Children.Add(glyph);
            header.Children.Add(labels);
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            var container = new Expander { Style = (Style)FindResource("ComponentCard"), Header = header,
                Content = content, Tag = actions, IsExpanded = expanded };
            NavigationLabel(container, display.Text);
            display.TextChanged += (_, _) =>
            {
                title.Text = display.Text;
                title.ToolTip = display.Text;
                NavigationLabel(container, display.Text);
                if (!initializing) RefreshIndex();
            };
            var controls = Toolbar(Field(EditionText.Get("ComponentDisplayName"), display));
            var groups = Toolbar();
            content.Children.Add(groups);
            var general = Stack();
            general.Margin = new Thickness(0,0,16,0);
            general.Children.Add(Heading(EditionText.Get("GeneralCard")));
            general.Children.Add(controls);
            groups.Children.Add(general);
            var defaultsGroup = Stack();
            var shareGroup = Stack();
            shareGroup.Children.Add(Heading(EditionText.Get("SupervisorTitle")));
            void Manage(string key, string icon, System.Action command)
            {
                var label = EditionText.Get(key);
                var symbol = Text(icon, 15);
                symbol.FontFamily = new FontFamily("Segoe MDL2 Assets");
                if (key == "DeleteComponent") symbol.SetResourceReference(ForegroundProperty, "SystemFillColorCriticalBrush");
                var button = Action(symbol, command);
                button.ToolTip = label;
                NavigationLabel(button, label);
                AutomationProperties.SetAutomationId(button, key);
                button.Width = 36;
                button.MinWidth = 36;
                button.Padding = new Thickness(0);
                button.Margin = new Thickness(2,0,2,0);
                actions.Children.Add(button);
            }
            bool legacySales = component.Type == ComponentType.PeriodCommission && component.SupervisorPercent is null;
            string rateLabel = EditionText.Get("ComponentSupervisorRate");
            var supervisor = NumberEntry(rateLabel, legacySales ? "" : Num(component.SupervisorPercent ?? 0), true, 246, !readOnly);
            supervisor.IsReadOnly = readOnly;
            shareGroup.Children.Add(Field(rateLabel, supervisor));
            if (legacySales) content.Children.Add(Secondary(EditionText.Get("LegacyRateHint")));
            StandardEditor? defaults = null;
            if (component.HasSellerStandard)
            {
                defaults = CreateStandardEditor(component, component.DefaultStandard
#if INTERNATIONAL_EDITION
                    , currency
#endif
                );
                defaults.Amount.IsReadOnly = readOnly;
                if (defaults.Rate is not null) defaults.Rate.IsReadOnly = readOnly;
                defaultsGroup.Children.Add(Heading(EditionText.Get("SellerDefaultsTitle")));
                defaultsGroup.Margin = new Thickness(0,0,16,0);
                groups.Children.Add(defaultsGroup);
                defaultsGroup.Children.Add(StandardFields(defaults
#if INTERNATIONAL_EDITION
                    , currency
#endif
                ));
                if (!readOnly && !component.UsesRewardRate)
                    content.Children.Add(Secondary(EditionText.Get("BaseSellerDefaultsHint")));
            }
            groups.Children.Add(shareGroup);
            bool legacyProduct = component.Type == ComponentType.ProductSales && !component.UsesRewardRate;
            if (legacyProduct) content.Children.Add(Secondary(EditionText.Get("LegacyFixedProductReward")));
            var rows = component.Type switch
            {
                ComponentType.PeriodCommission => new ObservableCollection<LevelEdit>(component.Commission.Count == 0
                    ? [new LevelEdit { Name = FinancialLimits.Standard, IsStandard = true, Threshold = EditionText.Get("100"), Multiplier = EditionText.Get("100") }]
                    : component.Commission.Select(x => new LevelEdit
                {
                    Name = x.Name, IsStandard = x.Name == FinancialLimits.Standard, Threshold = Num(x.SalesMultiplier),
                    Multiplier = Num(x.CommissionMultiplier), Supervisor = Num(x.SupervisorMultiplier)
                })),
                ComponentType.ProductSales when legacyProduct => new ObservableCollection<LevelEdit>(component.Products.Select(x => new LevelEdit
                {
#if INTERNATIONAL_EDITION
                    Name = x.Name, Threshold = Num(x.MinimumQuantity), Multiplier = currency.Number(x.Reward)
#else
                    Name = x.Name, Threshold = Num(x.MinimumQuantity), Multiplier = Num(x.Reward)
#endif
                })),
                ComponentType.ProductSales when previousTiers is not null => new ObservableCollection<LevelEdit>(previousTiers.Select(x => new LevelEdit
                { Name = x.Name, Threshold = Num(x.MinimumQuantity), Multiplier = "" })),
                ComponentType.ProductSales => new ObservableCollection<LevelEdit>(component.Recruitment.Select(x => new LevelEdit
                { Name = x.Name, Threshold = Num(x.MinimumCount), Multiplier = Num(x.Multiplier) })),
                _ => RewardEdits(component.Recruitment.Count == 0 ? null : component.Recruitment)
            };
            var columns = component.Type switch
            {
                ComponentType.PeriodCommission => new[] { (EditionText.Get("TierName"), nameof(LevelEdit.Name)), (EditionText.Get("SalesTargetMultiplier"), nameof(LevelEdit.Threshold)),
                    (EditionText.Get("CommissionMultiplier"), nameof(LevelEdit.Multiplier)), (EditionText.Get("SupervisorMultiplier"), nameof(LevelEdit.Supervisor)) },
                ComponentType.ProductSales when component.UsesRewardRate =>
                    [(EditionText.Get("TierName"), nameof(LevelEdit.Name)), (EditionText.Get("MinimumUnitsSold"), nameof(LevelEdit.Threshold)),
                    (EditionText.Get("ProductRewardRate"), nameof(LevelEdit.Multiplier))],
                ComponentType.ProductSales => [(EditionText.Get("TierName"), nameof(LevelEdit.Name)), (EditionText.Get("MinimumUnitsSold"), nameof(LevelEdit.Threshold)),
#if INTERNATIONAL_EDITION
                    ($"Fixed reward amount ({currency.Code})", nameof(LevelEdit.Multiplier))],
#else
                    ("مبلغ ثابت پاداش (ریال)", nameof(LevelEdit.Multiplier))],
#endif
                _ => [(EditionText.Get("TierName"), nameof(LevelEdit.Name)), (EditionText.Get("MinimumCount"), nameof(LevelEdit.Threshold)), (EditionText.Get("RewardMultiplier"), nameof(LevelEdit.Multiplier))]
            };
#if INTERNATIONAL_EDITION
            var table = RuleEditor(content, rows, readOnly || legacyProduct, component.Type, legacyProduct, currency, columns);
#else
            var table = RuleEditor(content, rows, readOnly || legacyProduct, component.Type, legacyProduct, columns);
#endif
            if (component.Type == ComponentType.PeriodCommission)
            {
                var oldMultiplier = table.Grid.Columns[3];
                void UpdateLegacyColumn() => oldMultiplier.Visibility = legacySales && string.IsNullOrWhiteSpace(supervisor.Text)
                    ? Visibility.Visible : Visibility.Collapsed;
                supervisor.TextChanged += (_, _) => UpdateLegacyColumn();
                UpdateLegacyColumn();
            }
            void Describe()
            {
                string percent = string.IsNullOrWhiteSpace(supervisor.Text)
                    ? (legacySales ? EditionText.Get("LegacyTierRate") : "—") : supervisor.Text + "%";
                string kind = MethodComponent.Label(component.Type);
                summary.Text = (display.Text == kind ? "" : kind + "   ·   ") +
#if INTERNATIONAL_EDITION
                    $"{Num(rows.Count)} {(rows.Count == 1 ? "tier" : EditionText.Get("TierCountLabel"))}   ·   {EditionText.Get("SupervisorTitle")}  {percent}";
#else
                    $"{Num(rows.Count)} {EditionText.Get("TierCountLabel")}   ·   {EditionText.Get("SupervisorTitle")}  {percent}";
#endif
            }
            Describe();
            supervisor.TextChanged += (_, _) => Describe();
            display.TextChanged += (_, _) => Describe();
            rows.CollectionChanged += (_, _) => Describe();
            var item = new ComponentEditor(component, display, supervisor, container, number, rows, defaults, table.Validate, table.ClearValidation);
            int index = position ?? edits.Count;
            edits.Insert(index, item);
            list.Children.Insert(index, container);
            EnableRuleTabNavigation([table.Grid]);
            if (!initializing)
            {
                RefreshIndex();
                Dispatcher.InvokeAsync(() => Reveal(container), System.Windows.Threading.DispatcherPriority.Loaded);
            }
            if (readOnly) return;
            if (legacyProduct)
                content.Children.Add(Toolbar(Action(EditionText.Get("ConvertProductToPercentage"), () =>
                {
                    if (!Confirm(EditionText.Get("ConfirmProductConversion"))) return;
                    int at = edits.IndexOf(item);
                    var converted = MethodComponent.CreateForConfiguration(ComponentType.ProductSales, display.Text)
                        with { SupervisorPercent = ReadNumber(supervisor) };
                    edits.RemoveAt(at);
                    list.Children.RemoveAt(at);
                    Add(converted, true, at, component.Products);
                    ((Expander)list.Children[at]).BringIntoView();
                    vm.Editing();
                }, true)));
            Manage("DuplicateComponent", "\uE8C8", () =>
            {
                if (!table.Validate()) return;
#if INTERNATIONAL_EDITION
                var copy = ReadComponent(item, currency);
#else
                var copy = ReadComponent(item);
#endif
                Add(copy.CopyForConfiguration(copy.DisplayName + EditionText.Get("Copy")), true, edits.IndexOf(item) + 1);
                vm.Editing();
            });
            Manage("DeleteComponent", "\uE74D", () =>
            {
                if (!Confirm($"{EditionText.Get("Remove")}{display.Text}{EditionText.Get("FromThisVersion")}")) return;
                double offset = scroll.VerticalOffset;
                edits.Remove(item);
                list.Children.Remove(container);
                RefreshIndex();
                scroll.ScrollToVerticalOffset(offset);
                vm.Editing();
            });
            Manage("MoveComponentUp", "\uE74A", () => Move(-1));
            Manage("MoveComponentDown", "\uE74B", () => Move(1));

            void Move(int direction)
            {
                if (!CommitGrid(table.Grid)) return;
                int index = edits.IndexOf(item) + direction;
                if (index < 0 || index >= edits.Count) return;
                double y = container.TranslatePoint(new Point(), scroll).Y;
                edits.Remove(item);
                edits.Insert(index, item);
                list.Children.Remove(container);
                list.Children.Insert(index, container);
                RefreshIndex();
                scroll.UpdateLayout();
                scroll.ScrollToVerticalOffset(scroll.VerticalOffset + container.TranslatePoint(new Point(), scroll).Y - y);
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
        var component = editor.Component with
        {
            DisplayName = editor.Name.Text,
            SupervisorPercent = editor.Component.Type == ComponentType.PeriodCommission &&
                editor.Component.SupervisorPercent is null && string.IsNullOrWhiteSpace(editor.Supervisor.Text)
                ? null : ReadNumber(editor.Supervisor),
            DefaultStandard = ReadStandard(editor.Defaults, !editor.Component.UsesRewardRate
#if INTERNATIONAL_EDITION
                , currency
#endif
            )
        };
        return component.Type switch
        {
            ComponentType.PeriodCommission => component with
            {
                Commission = editor.Rows.Select(x => new CommissionRule(x.Name, ParseEdit(x.Threshold, EditionText.Get("SalesTargetMultiplier_4fc53571")),
                    ParseEdit(x.Multiplier, EditionText.Get("CommissionMultiplier_cd14d6ce")), component.SupervisorPercent.HasValue ? 0 : ParseEdit(x.Supervisor, EditionText.Get("SupervisorMultiplier_6f4479b3")))).ToArray()
            },
            ComponentType.ProductSales when !component.UsesRewardRate => component,
            ComponentType.ProductSales => component with
            {
                Recruitment = editor.Rows.Select(x => new RewardRule(x.Name,
                    (int)ParseEdit(x.Threshold, EditionText.Get("MinimumUnitsSold")),
                    ParseEdit(x.Multiplier, EditionText.Get("ProductRewardRate")))).ToArray()
            },
            _ => component with { Recruitment = RewardRules(editor.Rows) }
        };
    }

    private sealed record ComponentEditor(MethodComponent Component, TextBox Name, TextBox Supervisor, Expander Container, TextBlock Number,
        ObservableCollection<LevelEdit> Rows, StandardEditor? Defaults, Func<bool> Validate, Action ClearValidation);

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
        panel.Children.Add(Toolbar(fields.Select(field => Field(MethodComponent.Label(field.Type), field.Box)).ToArray()));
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
                MethodComponent.CreateForConfiguration(field.Type, quantities[i] > 1 ? $"{MethodComponent.Label(field.Type)} {Num(n)}" : null))).ToArray();
            dialog.DialogResult = true;
        };
        panel.Children.Add(Toolbar(submit, new Wpf.Ui.Controls.Button { Content = EditionText.Get("Cancel"), IsCancel = true }));
        dialog.MaxHeight = SystemParameters.WorkArea.Height - 20;
        dialog.Content = Scroller(panel);
        dialog.Loaded += (_, _) => name.Focus();
        return dialog.ShowDialog() == true;
    }


    private (DataGrid Grid, Func<bool> Validate, Action ClearValidation) RuleEditor(StackPanel panel,
#if INTERNATIONAL_EDITION
        ObservableCollection<LevelEdit> rows, bool readOnly, ComponentType type, bool fixedAmount, CurrencyDefinition currency,
#else
        ObservableCollection<LevelEdit> rows, bool readOnly, ComponentType type, bool fixedAmount,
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
        bool IsAmount(DataGridColumn column) => fixedAmount && column.DisplayIndex == 2;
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
        grid.Height = Math.Clamp(rows.Count * 44 + 66, 104, 330);
        grid.BeginningEdit += (_, e) =>
        {
            if (!CanEditCell(grid, e.Row.Item, e.Column)) e.Cancel = true;
        };
        rows.CollectionChanged += (_, _) => grid.Height = Math.Clamp(rows.Count * 44 + 66, 104, 330);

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
        var tierHeading = Heading(EditionText.Get("TierSettings"));
        tierHeading.Margin = new Thickness(0, 10, 0, 10);
        panel.Children.Add(tierHeading);
        panel.Children.Add(stack);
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
                    if (column.Visibility != Visibility.Visible) continue;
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
