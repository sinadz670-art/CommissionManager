using System.Windows;
using System.Windows.Controls;
using CommissionManager.Application;
using CommissionManager.Domain;

namespace CommissionManager.App;

public partial class MainWindow
{
    private bool newPeriod;
    private bool performanceEdit;

    private async Task<UIElement> Periods()
    {
        var root = Stack();
        var all = await vm.Store.Periods();
        PeriodDetails? period = newPeriod ? null : all.FirstOrDefault(x => x.Id == periodId) ?? all.FirstOrDefault();
        if (period is not null) periodId = period.Id;
        root.Children.Add(PeriodToolbar(all, period?.Id, Screen.Periods, Action(EditionText.Get("NewPeriod"), async () =>
        {
            if (vm.Dirty && !Discard()) return;
            newPeriod = true;
            participantId = 0;
            performanceEdit = false;
            await Navigate(Screen.Periods, false);
        }, true)));

        if (period is null || (period.Status == PeriodStatus.Draft && !performanceEdit))
            root.Children.Add(PeriodForm(period));
        else if (period.Status == PeriodStatus.Draft)
            root.Children.Add(Toolbar(Secondary(EditionDates.Period(period)), Action(EditionText.Get("EditPeriodDetails"), async () =>
            {
                if (vm.Dirty && !Discard()) return;
                performanceEdit = false;
                await Navigate(Screen.Periods, false);
            })));
        else
            root.Children.Add(Surface(Text($"{EditionDates.Period(period)}   ·   {EditionDates.Date(period.Start)}{EditionText.Get("To")}{EditionDates.Date(period.End)}{EditionText.Get("Finalized_5b23cc46")}", 15, true)));

        if (period is not null)
        {
            var participants = await vm.Store.Participants(period.Id);
            root.Children.Add(await Participation(period, participants));
        }
        return Scroller(root);
    }

    private WrapPanel PeriodToolbar(IReadOnlyList<PeriodDetails> periods, long? selected, Screen next, params UIElement[] extra)
    {
        var currentPeriod = periods.FirstOrDefault(x => x.Id == selected);
#if INTERNATIONAL_EDITION
        var code = Choice(periods.Select(x => x.Currency.Code).Distinct().OrderBy(x => x, StringComparer.Ordinal).Prepend(""),
            value => string.IsNullOrEmpty(value) ? "All currencies" : value, currentPeriod?.Currency.Code ?? "");
#endif
        int[] years = periods.Select(x => x.Year).Distinct().OrderByDescending(x => x).Prepend(0).ToArray();
        var year = Choice(years, y => y == 0 ? EditionText.Get("AllYears") : YearLabel(y), currentPeriod?.Year ?? 0);
        var month = Choice(Enumerable.Range(0, 13), m => m == 0 ? EditionText.Get("AllMonths") : EditionDates.Months[m - 1], currentPeriod?.Month ?? 0);
        var campaign = new ComboBox { MinWidth = 235, MaxWidth = 410, FontSize = 15, MinHeight = 39,
            SelectedValuePath = nameof(Option<long>.Value), DisplayMemberPath = nameof(Option<long>.Label) };
        void Filter()
        {
            int y = year.SelectedValue is int a ? a : 0;
            int m = month.SelectedValue is int b ? b : 0;
#if INTERNATIONAL_EDITION
            var options = periods.Where(p => (y == 0 || p.Year == y) && (m == 0 || p.Month == m)
                && (code.SelectedValue is not string filter || filter == "" || p.Currency.Code == filter))
#else
            var options = periods.Where(p => (y == 0 || p.Year == y) && (m == 0 || p.Month == m))
#endif
                .Select(p => new Option<long>(p.Id, $"{EditionDates.Period(p)} · {State(p)}")).ToArray();
            campaign.ItemsSource = options;
            campaign.SelectedValue = options.Any(x => x.Value == selected) ? selected : options.FirstOrDefault()?.Value;
        }
        Filter();
        year.SelectionChanged += (_, _) => Filter();
        month.SelectionChanged += (_, _) => Filter();
#if INTERNATIONAL_EDITION
        code.SelectionChanged += (_, _) => Filter();
        return Toolbar([Field("Year", year), Field("Month", month), Field("Currency", code), Field("Sales period", campaign), Action("Show period", async () =>
#else
        return Toolbar([Field("سال", year), Field("ماه", month), Field("دوره فروش", campaign), Action("نمایش دوره", async () =>
#endif
        {
            if (vm.Dirty && !Discard()) return;
            periodId = Selected<long>(campaign, EditionText.Get("CreateOrSelectASalesPeriodFirst"));
            newPeriod = false;
            performanceEdit = false;
            participantId = 0;
            await Navigate(next, false);
        }), .. extra]);
    }

    private UIElement PeriodForm(PeriodDetails? period)
    {
        var form = Stack();
        form.Children.Add(Text(period is null ? EditionText.Get("NewSalesPeriod") : $"{EditionText.Get("PeriodDetails")}{State(period)}", 16, true));
        var campaign = Entry(EditionText.Get("Campaign"), period?.Campaign ?? "");
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        var start = Entry(EditionText.Get("StartDate"), EditionDates.Date(period?.Start ?? today));
        var end = Entry(EditionText.Get("EndDate"), EditionDates.Date(period?.End ?? today));
        var notes = Entry(EditionText.Get("NotesOptional"), period?.Notes ?? "", true, 330);
#if INTERNATIONAL_EDITION
        CurrencyDefinition assigned = period?.Currency ?? vm.Currencies.Default!;
        var currencies = vm.Currencies.Options;
        var currencySelector = Choice(currencies.Select(x => x.Code), code => currencies.Single(x => x.Code == code).Label, assigned.Code);
        if (period is null) form.Children.Add(Field("Period currency", currencySelector));
        else form.Children.Add(Secondary($"Period currency: {assigned.Label} ({assigned.Decimals} decimal places)"));
#endif
        form.Children.Add(Toolbar(Field(EditionText.Get("Campaign"), campaign), Field(EditionText.Get("StartYYYYMMDD"), start),
            Field(EditionText.Get("EndYYYYMMDD"), end), Field(EditionText.Get("NotesOptional"), notes)));

        async Task Save()
        {
            if (!EditionDates.TryDate(start.Text, out var from) || !EditionDates.TryDate(end.Text, out var until))
                throw new BusinessException(EditionText.Get("EnterAValidGregorianDateInYYYYMMDDFormat"));
            var (year, month) = EditionDates.YearMonth(from);
#if INTERNATIONAL_EDITION
            periodId = await vm.Store.SavePeriod(new PeriodDetails(period?.Id ?? 0, year, month, campaign.Text, from, until, notes.Text) { Currency = period is null ? currencies.Single(x => x.Code == Selected<string>(currencySelector)) : assigned });
#else
            periodId = await vm.Store.SavePeriod(new PeriodDetails(period?.Id ?? 0, year, month, campaign.Text, from, until, notes.Text));
#endif
            newPeriod = false;
            vm.Persisted();
            await Navigate(Screen.Periods, false);
        }
        savePage = Save;
#if INTERNATIONAL_EDITION
        currencySelector.SelectionChanged += (_, _) => vm.Editing();
#endif
        foreach (var field in new[] { campaign, start, end, notes })
            field.GotKeyboardFocus += (_, _) => savePage = Save;
        form.Children.Add(Toolbar(Action(EditionText.Get("SavePeriod"), Save, true)));
        return Surface(form);
    }

    private async Task<UIElement> Participation(PeriodDetails period, IReadOnlyList<Participant> participants)
    {
        var all = Stack();
        var table = Table(participants.Select(x => new PerformanceListRow(x)).ToArray(),
            (EditionText.Get("Seller"), "Name"), (EditionText.Get("MethodAndVersion"), "Method"), (EditionText.Get("PeriodCustomers"), "Customers"),
            (EditionText.Get("Invoices"), "Invoices"));
        table.Height = 225;
        var buttons = Toolbar();
        var part = participants.FirstOrDefault(x => x.Id == participantId);
        if (part is not null) table.SelectedItem = ((IEnumerable<PerformanceListRow>)table.ItemsSource).First(x => x.Model.Id == part.Id);
        all.Children.Add(Text($"{EditionText.Get("PeriodSellers")}{Num(participants.Count)})", 17, true));
        all.Children.Add(buttons);
        all.Children.Add(Surface(table, new Thickness(0)));

        async Task OpenReport()
        {
            var selected = table.SelectedItem as PerformanceListRow;
            if (selected is null) throw new BusinessException(EditionText.Get("SelectASellerFromTheTable"));
            if (vm.Dirty && !Discard()) return;
            participantId = selected.Model.Id;
            await Navigate(Screen.SellerReport, false);
        }

        buttons.Children.Add(Action(EditionText.Get("SellerReport"), OpenReport));
        buttons.Children.Add(Action(EditionText.Get("SupervisorReport"), () => Navigate(Screen.Supervisor)));
        if (period.Status == PeriodStatus.Finalized)
        {
            var reason = Entry(EditionText.Get("ReasonForRevision"), "", false, 270);
            all.Children.Add(Toolbar(Field(EditionText.Get("ReasonForRevision"), reason), Action(EditionText.Get("CreateRevision"), async () =>
            {
                if (!Confirm(EditionText.Get("CreateADraftRevisionOfThisPeriod"))) return;
                periodId = await vm.Store.RevisePeriod(period.Id, reason.Text);
                participantId = 0;
                vm.Persisted(EditionText.Get("DraftRevisionCreated"));
                await Navigate(Screen.Periods, false);
            })));
            table.MouseDoubleClick += async (_, _) => await vm.Execute(OpenReport);
            return all;
        }

#if INTERNATIONAL_EDITION
        var compatible = (await vm.Store.Methods()).Where(x => !x.Archived && x.Currency.CompatibleWith(period.Currency))
            .Select(x => x.Id).ToHashSet();
#endif
        var sellers = (await vm.Store.Sellers()).Where(x => x.Status == SellerStatus.Active &&
#if INTERNATIONAL_EDITION
            compatible.Contains(x.MethodId) && participants.All(p => p.SellerId != x.Id)).ToArray();
        if (sellers.Length == 0 && participants.Count == 0)
            all.Children.Add(Secondary($"Assign an active seller a commission method in {period.Currency.Code} before adding them."));
#else
            participants.All(p => p.SellerId != x.Id)).ToArray();
#endif
        var candidates = Choice(sellers.Select(x => x.Id), id => sellers.Single(x => x.Id == id).Name, sellers.FirstOrDefault()?.Id ?? 0L);
        if (sellers.Length > 0)
        {
            all.Children.Add(Toolbar(Field(EditionText.Get("ActiveSeller"), candidates), Action(EditionText.Get("AddSeller"), () => Add([Selected<long>(candidates)])),
                Action(EditionText.Get("AddAllCompatibleActiveSellers"), () => Add(null))));
        }
        async Task Add(IReadOnlyCollection<long>? ids)
        {
            if (vm.Dirty && !Discard()) return;
            int count = await vm.Store.AddParticipants(period.Id, ids);
#if INTERNATIONAL_EDITION
            vm.Persisted($"Added {Num(count)} sellers to the period.");
#else
            vm.Persisted($"{Num(count)} فروشنده به دوره اضافه شد.");
#endif
            await Navigate(Screen.Periods, false);
        }
        async Task Edit()
        {
            if (table.SelectedItem is not PerformanceListRow row)
                throw new BusinessException(EditionText.Get("SelectASellerFromTheTable"));
            if (vm.Dirty && !Discard()) return;
            participantId = row.Model.Id;
            performanceEdit = true;
            await Navigate(Screen.Periods, false);
        }
        table.MouseDoubleClick += async (_, _) => await vm.Execute(Edit);
        buttons.Children.Add(Action(EditionText.Get("EditPerformance"), Edit, true));
        buttons.Children.Add(Action(EditionText.Get("RemoveSellerFromPeriod"), async () =>
        {
            if (table.SelectedItem is not PerformanceListRow row)
                throw new BusinessException(EditionText.Get("SelectASellerFromTheTable"));
            if (vm.Dirty && !Discard()) return;
            if (!Confirm(EditionText.Get("RemoveThisSellerSPerformanceFromTheDraft"))) return;
            await vm.Store.RemoveParticipant(period.Id, row.Model.Id);
            participantId = 0;
            performanceEdit = false;
            vm.Persisted(EditionText.Get("SellerRemovedFromPeriod"));
            await Navigate(Screen.Periods, false);
        }));
        buttons.Children.Add(Action(EditionText.Get("FinalizePeriod"), async () =>
        {
            if (vm.Dirty) throw new BusinessException(EditionText.Get("SaveYourFormChangesFirst"));
            if (!Confirm(EditionText.Get("FinalizeAndLockThisPeriodLaterChangesRequireASeparateRevision"))) return;
            await vm.Store.FinalizePeriod(period.Id);
            performanceEdit = false;
            vm.Persisted(EditionText.Get("PeriodFinalizedAndLocked"));
            await Navigate(Screen.Periods, false);
        }));
#if INTERNATIONAL_EDITION
        if (performanceEdit && part is not null) all.Children.Add(PerformanceForm(part, period.Currency, await vm.Store.ParticipationComponents(period.Id, part.Id)));
#else
        if (performanceEdit && part is not null) all.Children.Add(PerformanceForm(part, await vm.Store.ParticipationComponents(period.Id, part.Id)));
#endif
        return all;
    }

#if INTERNATIONAL_EDITION
    private UIElement PerformanceForm(Participant model, CurrencyDefinition currency, IReadOnlyList<AssignedComponent> components)
#else
    private UIElement PerformanceForm(Participant model, IReadOnlyList<AssignedComponent> components)
#endif
    {
        var children = Stack();
        children.Children.Add(Text($"{EditionText.Get("PeriodPerformance")}{model.Name} ({model.Code})", 16, true));
        var customers = NumberEntry(EditionText.Get("NumberOfPeriodCustomers"), Num(model.Input.Customers));
        var invoices = NumberEntry(EditionText.Get("NumberOfFinalInvoices"), Num(model.Input.Invoices));
        children.Children.Add(Toolbar(Field(EditionText.Get("PeriodCustomers"), customers), Field(EditionText.Get("FinalInvoices"), invoices),
            AssignedField(EditionText.Get("AssignedMethodVersion"), $"{model.Method}{EditionText.Get("Version")}{Num(model.MethodVersion)}", false)));

        var fields = new List<(AssignedComponent Component, TextBox Actual)>();
        var engine = components.Any(x => x.Rule.Type == ComponentType.ProductSales) ? ApprovedRules.CreateEngine() : null;
        foreach (var component in components)
        {
            var rule = component.Rule;
            var group = Stack();
            group.Children.Add(Heading(rule.DisplayName, 19));
            bool sales = rule.Type == ComponentType.PeriodCommission;
            string label = rule.Type switch
            {
#if INTERNATIONAL_EDITION
                ComponentType.PeriodCommission => $"Sales amount ({currency.Code})",
#else
                ComponentType.PeriodCommission => "مبلغ فروش (ریال)",
#endif
                ComponentType.RetailRecruitmentReward => EditionText.Get("RetailersRecruitedOrReactivated"),
                ComponentType.WholesaleRecruitmentReward => EditionText.Get("WholesalersRecruitedOrReactivated"),
                _ => EditionText.Get("UnitsSold")
            };
#if INTERNATIONAL_EDITION
            var actual = sales ? MoneyEntry(label, currency, component.Actual.Sales) : NumberEntry(label, Num(component.Actual.Quantity));
#else
            var actual = NumberEntry(label, sales ? Num(component.Actual.Sales) : Num(component.Actual.Quantity));
#endif
            fields.Add((component, actual));
            var line = Toolbar(Field(label, actual));
            if (sales)
            {
#if INTERNATIONAL_EDITION
                line.Children.Add(AssignedField("Assigned sales target", Money(currency, component.Standard?.SalesTarget, true)));
#else
                line.Children.Add(AssignedField("فروش استاندارد دوره (ریال)", Num(component.Standard?.SalesTarget)));
#endif
                line.Children.Add(AssignedField(EditionText.Get("AssignedCommissionRate"), Num(component.Standard?.Rate)));
            }
            if (rule.Type == ComponentType.ProductSales && component.Standard?.Reward is long productBase)
                line.Children.Add(AssignedField(EditionText.Get("StandardProductRewardAmount"),
#if INTERNATIONAL_EDITION
                    Money(currency, productBase, true)));
#else
                    Num(productBase)));
#endif
            else if (component.Standard?.Reward is long reward)
#if INTERNATIONAL_EDITION
                line.Children.Add(AssignedField("Standard reward", Money(currency, reward, true)));
#else
                line.Children.Add(AssignedField("پاداش استاندارد (ریال)", Num(reward)));
#endif
            bool legacyRate = sales && component.SupervisorPercent is null;
            line.Children.Add(AssignedField(EditionText.Get("ComponentSupervisorRate"),
                legacyRate ? EditionText.Get("LegacyTierRate") : Num(component.SupervisorPercent ?? 0), !legacyRate));
            line.Children.Add(Action(EditionText.Get("ChangePeriodDisplayName"), async () =>
            {
                if (vm.Dirty) throw new BusinessException(EditionText.Get("SaveThePerformanceBeforeChangingTheDisplayName"));
                if (!UnlockBaseSettings()) return;
                string? displayName = PeriodComponentName(rule.DisplayName);
                if (displayName is null) return;
                await vm.Store.RenamePeriodComponent(model.PeriodId, rule.Id, displayName);
                vm.Persisted(EditionText.Get("ComponentDisplayNameSavedForThisPeriod"));
                await Navigate(Screen.Periods, false);
            }));
            group.Children.Add(line);
            if (rule.Type == ComponentType.ProductSales)
            {
                var tiers = rule.UsesRewardRate
                    ? rule.Recruitment.OrderBy(x => x.MinimumCount).Select(x =>
                        (x.Name, Minimum: Num(x.MinimumCount), Reward: Num(x.Multiplier) + "%")).ToArray()
                    : rule.Products.OrderBy(x => x.MinimumQuantity).Select(x =>
#if INTERNATIONAL_EDITION
                    (x.Name, Minimum: Num(x.MinimumQuantity), Reward: Money(currency, x.Reward, true))).ToArray();
#else
                    (x.Name, Minimum: Num(x.MinimumQuantity), Reward: Num(x.Reward))).ToArray();
#endif
                var grid = Table(tiers.Select(x => new { x.Name, x.Minimum, x.Reward }).ToArray(),
                    (EditionText.Get("TierName"), "Name"), (EditionText.Get("MinimumUnitsSold"), "Minimum"),
                    (EditionText.Get(rule.UsesRewardRate ? "ProductRewardRate" : "TierReward"), "Reward"));
                grid.Height = Math.Clamp(tiers.Length * 40 + 72, 110, 260);
                grid.IsTabStop = false;
                var reached = Secondary("");
                var rate = Secondary("");
                var payout = Text("", 15, true);
                foreach (var item in new[] { reached, rate, payout }) item.Margin = new Thickness(0, 0, 20, 8);
                group.Children.Add(Toolbar(reached, rate, payout));
                group.Children.Add(new Expander { Header = EditionText.Get("AssignedRewardTiers"), Content = grid });
                actual.TextChanged += (_, _) => ShowProductReward();
                ShowProductReward();

                void ShowProductReward()
                {
                    var result = NumericInput.TryParse(actual.Text, out var quantity) && quantity >= 0m
                        && quantity <= int.MaxValue && quantity == decimal.Truncate(quantity)
                        ? engine!.CalculateComponents([component with { Actual = component.Actual with { Quantity = (int)quantity } }]).Single()
                        : null;
                    reached.Text = $"{EditionText.Get("TierReached")}: {result?.AchievedLevel ?? (result is null ? "—" : EditionText.Get("BelowMinimumTier"))}";
                    decimal? coefficient = result?.Recruitment?.Levels.SingleOrDefault(x => x.Achieved)?.Multiplier;
                    rate.Text = rule.UsesRewardRate
                        ? $"{EditionText.Get("ApplicableProductRate")}: {(coefficient is decimal percentage ? Num(percentage) + "%" : "—")}"
                        : EditionText.Get("LegacyFixedProductReward");
#if INTERNATIONAL_EDITION
                    payout.Text = $"{EditionText.Get("RewardEarned")}: {Money(currency, result?.Amount, true)}";
#else
                    payout.Text = $"{EditionText.Get("RewardEarned")}: {Num(result?.Amount)}";
#endif
                }
            }
            children.Children.Add(Surface(group));
        }
        if (engine is null) children.Children.Add(Secondary(EditionText.Get("NoProductsInAssignedVersion")));
        if (fields.Count == 0) children.Children.Add(Secondary(EditionText.Get("ThisMethodHasNoComponentsThatRequirePerformanceInputs")));

        async Task Save()
        {
            var values = fields.Select(x => x.Component.Rule.Type == ComponentType.PeriodCommission
#if INTERNATIONAL_EDITION
                ? new ComponentInput(x.Component.Rule.Id, Sales: Minor(currency, x.Actual.Text))
#else
                ? new ComponentInput(x.Component.Rule.Id, Sales: Whole(x.Actual))
#endif
                : new ComponentInput(x.Component.Rule.Id, Quantity: (int)Whole(x.Actual, int.MaxValue))).ToArray();
            await vm.Store.SaveComponentPerformance(model.PeriodId, model.Id, (int)Whole(customers, int.MaxValue),
                (int)Whole(invoices, int.MaxValue), values);
            vm.Persisted(EditionText.Get("PeriodPerformanceSaved"));
            await Navigate(Screen.Periods, false);
        }
        savePage = Save;
        foreach (var field in fields.Select(x => x.Actual).Prepend(invoices).Prepend(customers))
            field.GotKeyboardFocus += (_, _) => savePage = Save;
        children.Children.Add(Toolbar(Action(EditionText.Get("SavePerformance"), Save, true)));
        return Surface(children);

        FrameworkElement AssignedField(string label, string value, bool numeric = true)
        {
            var box = Entry(label, value, track: false, width: label == EditionText.Get("ComponentSupervisorRate") ? 246 : 196);
            box.IsReadOnly = true;
            box.IsTabStop = false;
            box.SetResourceReference(BackgroundProperty, "LayerFillColorDefaultBrush");
            if (numeric)
            {
                box.FlowDirection = FlowDirection.LeftToRight;
                box.TextAlignment = TextAlignment.Right;
            }
            return Field(label, box);
        }
    }

    private string? PeriodComponentName(string currentName)
    {
        var dialog = new Window
        {
            Title = EditionText.Get("ComponentDisplayNameForThisPeriod"), Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner,
#if INTERNATIONAL_EDITION
            FlowDirection = FlowDirection.LeftToRight, SizeToContent = SizeToContent.Height, Width = 465,
#else
            FlowDirection = FlowDirection.RightToLeft, SizeToContent = SizeToContent.Height, Width = 465,
#endif
            ResizeMode = ResizeMode.NoResize, FontFamily = FontFamily, ShowInTaskbar = false
        };
        dialog.SetResourceReference(BackgroundProperty, "ApplicationBackgroundBrush");
        dialog.SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");
        var panel = Stack();
        panel.Margin = new Thickness(18);
        var name = Entry(EditionText.Get("ComponentDisplayName"), currentName, false, 350);
        name.MaxLength = 120;
        var validation = Text("", 13);
        validation.SetResourceReference(TextBlock.ForegroundProperty, "SystemFillColorCriticalBrush");
        var ok = new Wpf.Ui.Controls.Button { Content = EditionText.Get("SaveDisplayName"), IsDefault = true };
        ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) validation.Text = EditionText.Get("EnterADisplayName");
            else dialog.DialogResult = true;
        };
        panel.Children.Add(Secondary(EditionText.Get("ThePeriodReportWillUseThisDisplayName")));
        panel.Children.Add(Field(EditionText.Get("ComponentDisplayName"), name));
        panel.Children.Add(validation);
        panel.Children.Add(Toolbar(ok, new Wpf.Ui.Controls.Button { Content = EditionText.Get("Cancel"), IsCancel = true }));
        dialog.Content = panel;
        dialog.Loaded += (_, _) => { name.Focus(); name.SelectAll(); };
        return dialog.ShowDialog() == true ? name.Text : null;
    }


    private sealed record PerformanceListRow(Participant Model)
    {
        public string Name => Model.Name;
        public string Method => $"{Model.Method} · {Num(Model.MethodVersion)}";
        public string Customers => Num(Model.Input.Customers);
        public string Invoices => Num(Model.Input.Invoices);
    }
}
