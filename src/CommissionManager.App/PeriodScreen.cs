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
        root.Children.Add(PeriodToolbar(all, period?.Id, Screen.Periods, Action("New period", async () =>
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
            root.Children.Add(Toolbar(Secondary(EnglishDates.Period(period)), Action("Edit period details", async () =>
            {
                if (vm.Dirty && !Discard()) return;
                performanceEdit = false;
                await Navigate(Screen.Periods, false);
            })));
        else
            root.Children.Add(Surface(Text($"{EnglishDates.Period(period)}   ·   {EnglishDates.Date(period.Start)} to {EnglishDates.Date(period.End)}   ·   Finalized", 15, true)));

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
        var code = Choice(periods.Select(x => x.Currency.Code).Distinct().OrderBy(x => x, StringComparer.Ordinal).Prepend(""),
            value => string.IsNullOrEmpty(value) ? "All currencies" : value, currentPeriod?.Currency.Code ?? "");
        int[] years = periods.Select(x => x.Year).Distinct().OrderByDescending(x => x).Prepend(0).ToArray();
        var year = Choice(years, y => y == 0 ? "All years" : YearLabel(y), currentPeriod?.Year ?? 0);
        var month = Choice(Enumerable.Range(0, 13), m => m == 0 ? "All months" : EnglishDates.Months[m - 1], currentPeriod?.Month ?? 0);
        var campaign = new ComboBox { MinWidth = 235, MaxWidth = 410, MinHeight = 32,
            SelectedValuePath = nameof(Option<long>.Value), DisplayMemberPath = nameof(Option<long>.Label) };
        void Filter()
        {
            int y = year.SelectedValue is int a ? a : 0;
            int m = month.SelectedValue is int b ? b : 0;
            var options = periods.Where(p => (y == 0 || p.Year == y) && (m == 0 || p.Month == m)
                && (code.SelectedValue is not string filter || filter == "" || p.Currency.Code == filter))
                .Select(p => new Option<long>(p.Id, $"{EnglishDates.Period(p)} · {State(p)}")).ToArray();
            campaign.ItemsSource = options;
            campaign.SelectedValue = options.Any(x => x.Value == selected) ? selected : options.FirstOrDefault()?.Value;
        }
        Filter();
        year.SelectionChanged += (_, _) => Filter();
        month.SelectionChanged += (_, _) => Filter();
        code.SelectionChanged += (_, _) => Filter();
        return Toolbar([Field("Year", year), Field("Month", month), Field("Currency", code), Field("Sales period", campaign), Action("Show period", async () =>
        {
            if (vm.Dirty && !Discard()) return;
            periodId = Selected<long>(campaign, "Create or select a sales period first.");
            newPeriod = false;
            performanceEdit = false;
            participantId = 0;
            await Navigate(next, false);
        }), .. extra]);
    }

    private UIElement PeriodForm(PeriodDetails? period)
    {
        var form = Stack();
        form.Children.Add(Text(period is null ? "New sales period" : $"Period details · {State(period)}", 16, true));
        var campaign = Entry("Campaign", period?.Campaign ?? "");
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        var start = Entry("Start date", EnglishDates.Date(period?.Start ?? today));
        var end = Entry("End date", EnglishDates.Date(period?.End ?? today));
        var notes = Entry("Notes (optional)", period?.Notes ?? "", true, 330);
        CurrencyDefinition assigned = period?.Currency ?? vm.Currencies.Default!;
        var currencies = vm.Currencies.Options;
        var currencySelector = Choice(currencies.Select(x => x.Code), code => currencies.Single(x => x.Code == code).Label, assigned.Code);
        if (period is null) form.Children.Add(Field("Period currency", currencySelector));
        else form.Children.Add(Secondary($"Period currency: {assigned.Label} ({assigned.Decimals} decimal places)"));
        form.Children.Add(Toolbar(Field("Campaign", campaign), Field("Start (YYYY-MM-DD)", start),
            Field("End (YYYY-MM-DD)", end), Field("Notes (optional)", notes)));

        async Task Save()
        {
            if (!EnglishDates.TryDate(start.Text, out var from) || !EnglishDates.TryDate(end.Text, out var until))
                throw new BusinessException("Enter a valid Gregorian date in YYYY-MM-DD format.");
            var (year, month) = EnglishDates.YearMonth(from);
            periodId = await vm.Store.SavePeriod(new PeriodDetails(period?.Id ?? 0, year, month, campaign.Text, from, until, notes.Text) { Currency = period is null ? currencies.Single(x => x.Code == Selected<string>(currencySelector)) : assigned });
            newPeriod = false;
            vm.Persisted();
            await Navigate(Screen.Periods, false);
        }
        savePage = Save;
        currencySelector.SelectionChanged += (_, _) => vm.Editing();
        foreach (var field in new[] { campaign, start, end, notes })
            field.GotKeyboardFocus += (_, _) => savePage = Save;
        form.Children.Add(Toolbar(Action("Save period", Save, true)));
        return Surface(form);
    }

    private async Task<UIElement> Participation(PeriodDetails period, IReadOnlyList<Participant> participants)
    {
        var all = Stack();
        var table = Table(participants.Select(x => new PerformanceListRow(x)).ToArray(),
            ("Seller", "Name"), ("Method and version", "Method"), ("Period customers", "Customers"),
            ("Invoices", "Invoices"));
        table.Height = 225;
        var buttons = Toolbar();
        var part = participants.FirstOrDefault(x => x.Id == participantId);
        if (part is not null) table.SelectedItem = ((IEnumerable<PerformanceListRow>)table.ItemsSource).First(x => x.Model.Id == part.Id);
        all.Children.Add(Text($"Period sellers ({Num(participants.Count)})", 17, true));
        all.Children.Add(buttons);
        all.Children.Add(Surface(table, new Thickness(0)));

        async Task OpenReport()
        {
            var selected = table.SelectedItem as PerformanceListRow;
            if (selected is null) throw new BusinessException("Select a seller from the table.");
            if (vm.Dirty && !Discard()) return;
            participantId = selected.Model.Id;
            await Navigate(Screen.SellerReport, false);
        }

        buttons.Children.Add(Action("Seller report", OpenReport));
        buttons.Children.Add(Action("Supervisor report", () => Navigate(Screen.Supervisor)));
        if (period.Status == PeriodStatus.Finalized)
        {
            var reason = Entry("Reason for revision", "", false, 270);
            all.Children.Add(Toolbar(Field("Reason for revision", reason), Action("Create revision", async () =>
            {
                if (!Confirm("Create a draft revision of this period?")) return;
                periodId = await vm.Store.RevisePeriod(period.Id, reason.Text);
                participantId = 0;
                vm.Persisted("Draft revision created.");
                await Navigate(Screen.Periods, false);
            })));
            table.MouseDoubleClick += async (_, _) => await vm.Execute(OpenReport);
            return all;
        }

        var compatible = (await vm.Store.Methods()).Where(x => !x.Archived && x.Currency.CompatibleWith(period.Currency))
            .Select(x => x.Id).ToHashSet();
        var sellers = (await vm.Store.Sellers()).Where(x => x.Status == SellerStatus.Active &&
            compatible.Contains(x.MethodId) && participants.All(p => p.SellerId != x.Id)).ToArray();
        if (sellers.Length == 0 && participants.Count == 0)
            all.Children.Add(Secondary($"Assign an active seller a commission method in {period.Currency.Code} before adding them."));
        var candidates = Choice(sellers.Select(x => x.Id), id => sellers.Single(x => x.Id == id).Name, sellers.FirstOrDefault()?.Id ?? 0L);
        if (sellers.Length > 0)
        {
            all.Children.Add(Toolbar(Field("Active seller", candidates), Action("Add seller", () => Add([Selected<long>(candidates)])),
                Action("Add all compatible active sellers", () => Add(null))));
        }
        async Task Add(IReadOnlyCollection<long>? ids)
        {
            if (vm.Dirty && !Discard()) return;
            int count = await vm.Store.AddParticipants(period.Id, ids);
            vm.Persisted($"Added {Num(count)} sellers to the period.");
            await Navigate(Screen.Periods, false);
        }
        async Task Edit()
        {
            if (table.SelectedItem is not PerformanceListRow row)
                throw new BusinessException("Select a seller from the table.");
            if (vm.Dirty && !Discard()) return;
            participantId = row.Model.Id;
            performanceEdit = true;
            await Navigate(Screen.Periods, false);
        }
        table.MouseDoubleClick += async (_, _) => await vm.Execute(Edit);
        buttons.Children.Add(Action("Edit performance", Edit, true));
        buttons.Children.Add(Action("Remove seller from period", async () =>
        {
            if (table.SelectedItem is not PerformanceListRow row)
                throw new BusinessException("Select a seller from the table.");
            if (vm.Dirty && !Discard()) return;
            if (!Confirm("Remove this seller's performance from the draft?")) return;
            await vm.Store.RemoveParticipant(period.Id, row.Model.Id);
            participantId = 0;
            performanceEdit = false;
            vm.Persisted("Seller removed from period.");
            await Navigate(Screen.Periods, false);
        }));
        buttons.Children.Add(Action("Finalize Period", async () =>
        {
            if (vm.Dirty) throw new BusinessException("Save your form changes first.");
            if (!Confirm("Finalize and lock this period? Later changes require a separate revision.")) return;
            await vm.Store.FinalizePeriod(period.Id);
            performanceEdit = false;
            vm.Persisted("Period finalized and locked.");
            await Navigate(Screen.Periods, false);
        }));
        if (performanceEdit && part is not null) all.Children.Add(PerformanceForm(part, period.Currency, await vm.Store.ParticipationComponents(period.Id, part.Id)));
        return all;
    }

    private UIElement PerformanceForm(Participant model, CurrencyDefinition currency, IReadOnlyList<AssignedComponent> components)
    {
        var children = Stack();
        children.Children.Add(Text($"Period performance · {model.Name} ({model.Code})", 16, true));
        var customers = NumberEntry("Number of period customers", Num(model.Input.Customers));
        var invoices = NumberEntry("Number of final invoices", Num(model.Input.Invoices));
        children.Children.Add(Toolbar(Field("Period customers", customers), Field("Final invoices", invoices),
            AssignedField("Assigned method version", $"{model.Method} · Version {Num(model.MethodVersion)}", false)));

        var fields = new List<(AssignedComponent Component, TextBox Actual)>();
        foreach (var component in components)
        {
            var rule = component.Rule;
            var group = Stack();
            group.Children.Add(Text(rule.DisplayName, 15, true));
            bool sales = rule.Type == ComponentType.PeriodCommission;
            string label = rule.Type switch
            {
                ComponentType.PeriodCommission => $"Sales amount ({currency.Code})",
                ComponentType.RetailRecruitmentReward => "Retailers recruited or reactivated",
                ComponentType.WholesaleRecruitmentReward => "Wholesalers recruited or reactivated",
                _ => "Units sold"
            };
            var actual = sales ? MoneyEntry(label, currency, component.Actual.Sales) : NumberEntry(label, Num(component.Actual.Quantity));
            fields.Add((component, actual));
            var line = Toolbar(Field(label, actual));
            if (sales)
            {
                line.Children.Add(AssignedField("Assigned sales target", Money(currency, component.Standard?.SalesTarget, true)));
                line.Children.Add(AssignedField("Assigned commission rate", Num(component.Standard?.Rate)));
            }
            if (component.Standard?.Reward is long reward)
                line.Children.Add(AssignedField("Standard reward", Money(currency, reward, true)));
            line.Children.Add(Action("Change period display name", async () =>
            {
                if (vm.Dirty) throw new BusinessException("Save the performance before changing the display name.");
                if (!UnlockBaseSettings()) return;
                string? displayName = PeriodComponentName(rule.DisplayName);
                if (displayName is null) return;
                await vm.Store.RenamePeriodComponent(model.PeriodId, rule.Id, displayName);
                vm.Persisted("Component display name saved for this period.");
                await Navigate(Screen.Periods, false);
            }));
            group.Children.Add(line);
            if (rule.Type == ComponentType.ProductSales)
            {
                var tiers = rule.Products.OrderBy(x => x.MinimumQuantity).Select(x => new
                    { x.Name, Minimum = Num(x.MinimumQuantity), Reward = Money(currency, x.Reward, true) }).ToArray();
                var grid = Table(tiers, ("Tier name", "Name"), ("Minimum units sold", "Minimum"), ("Tier reward", "Reward"));
                grid.Height = Math.Clamp(tiers.Length * 33 + 44, 81, 198);
                grid.IsTabStop = false;
                group.Children.Add(new Expander { Header = "Assigned reward tiers", Content = grid });
            }
            children.Children.Add(group);
        }
        if (fields.Count == 0) children.Children.Add(Secondary("This method has no components that require performance inputs."));

        async Task Save()
        {
            var values = fields.Select(x => x.Component.Rule.Type == ComponentType.PeriodCommission
                ? new ComponentInput(x.Component.Rule.Id, Sales: Minor(currency, x.Actual.Text))
                : new ComponentInput(x.Component.Rule.Id, Quantity: (int)Whole(x.Actual, int.MaxValue))).ToArray();
            await vm.Store.SaveComponentPerformance(model.PeriodId, model.Id, (int)Whole(customers, int.MaxValue),
                (int)Whole(invoices, int.MaxValue), values);
            vm.Persisted("Period performance saved.");
            await Navigate(Screen.Periods, false);
        }
        savePage = Save;
        foreach (var field in fields.Select(x => x.Actual).Prepend(invoices).Prepend(customers))
            field.GotKeyboardFocus += (_, _) => savePage = Save;
        children.Children.Add(Toolbar(Action("Save performance", Save, true)));
        return Surface(children);

        FrameworkElement AssignedField(string label, string value, bool numeric = true)
        {
            var box = Entry(label, value, track: false);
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
            Title = "Component display name for this period", Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FlowDirection = FlowDirection.LeftToRight, SizeToContent = SizeToContent.Height, Width = 465,
            ResizeMode = ResizeMode.NoResize, FontFamily = FontFamily, ShowInTaskbar = false
        };
        dialog.SetResourceReference(BackgroundProperty, "ApplicationBackgroundBrush");
        dialog.SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");
        var panel = Stack();
        panel.Margin = new Thickness(18);
        var name = Entry("Component display name", currentName, false, 350);
        name.MaxLength = 120;
        var validation = Text("", 13);
        validation.SetResourceReference(TextBlock.ForegroundProperty, "SystemFillColorCriticalBrush");
        var ok = new Wpf.Ui.Controls.Button { Content = "Save display name", IsDefault = true };
        ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) validation.Text = "Enter a display name.";
            else dialog.DialogResult = true;
        };
        panel.Children.Add(Secondary("The period report will use this display name."));
        panel.Children.Add(Field("Component display name", name));
        panel.Children.Add(validation);
        panel.Children.Add(Toolbar(ok, new Wpf.Ui.Controls.Button { Content = "Cancel", IsCancel = true }));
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
