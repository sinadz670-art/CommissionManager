using System.Windows;
using System.Windows.Controls;
using CommissionManager.Application;
using CommissionManager.Domain;

namespace CommissionManager.App;

public partial class MainWindow
{
    private bool newSeller;
    private string sellerSearch = "";
    private int sellerFilter = -1;

    private async Task<UIElement> Sellers()
    {
        var sellers = await vm.Store.Sellers();
        var methods = await vm.Store.Methods();
        var selected = newSeller ? null : sellers.FirstOrDefault(x => x.Id == sellerId);
        var root = Stack();
        var filter = Entry(EditionText.Get("SearchNameOrCode"), sellerSearch, false);
        var states = Choice(new[] { -1, 0, 1, 2 }, x => x < 0 ? EditionText.Get("AllStatuses") : State((SellerStatus)x), sellerFilter);
        var table = Table(Array.Empty<SellerListRow>(), (EditionText.Get("SellerName"), "Name"), (EditionText.Get("DisplayNameOrAlias"), "Alias"),
            (EditionText.Get("SellerCode"), "Code"), (EditionText.Get("Customers"), "Customers"), (EditionText.Get("Status"), "Status"));
        table.Height = 202;
        void Filter()
        {
            sellerSearch = filter.Text;
            sellerFilter = states.SelectedValue is int status ? status : -1;
            string key = SellerValidator.Key(sellerSearch);
            table.ItemsSource = sellers.Where(x => (sellerFilter < 0 || (int)x.Status == sellerFilter) &&
                SellerValidator.Key($"{x.Name} {x.Alias} {x.Code}").Contains(key, StringComparison.Ordinal))
                .Select(x => new SellerListRow(x)).ToArray();
        }
        Filter();
        filter.TextChanged += (_, _) => Filter();
        states.SelectionChanged += (_, _) => Filter();
        table.MouseDoubleClick += async (_, _) => await vm.Execute(Open);
        root.Children.Add(Toolbar(Field(EditionText.Get("SearchNameOrCode"), filter), Field(EditionText.Get("Status"), states),
            Action(EditionText.Get("NewSeller"), async () =>
            {
                if (vm.Dirty && !Discard()) return;
                newSeller = true;
                sellerId = 0;
                await Navigate(Screen.Sellers, false);
            }, true), Action(EditionText.Get("OpenSeller"), Open)));
        root.Children.Add(Surface(table, new Thickness(0)));
        if (selected is not null || newSeller || sellers.Count == 0)
        {
            var configurations = new Dictionary<long, MethodDetails>();
            foreach (var method in methods.Where(x => !x.Archived || x.Id == selected?.MethodId))
                configurations[method.Id] = await vm.Store.Method(method.Id);
            root.Children.Add(SellerForm(selected, methods, configurations));
        }
        else root.Children.Add(Secondary(EditionText.Get("OpenASellerRecordToEditItOrViewHistory")));
        return Scroller(root);

        async Task Open()
        {
            if (table.SelectedItem is not SellerListRow row || (vm.Dirty && !Discard())) return;
            newSeller = false;
            sellerId = row.Seller.Id;
            await Navigate(Screen.Sellers, false);
        }
    }

    private UIElement SellerForm(SellerDetails? model, IReadOnlyList<MethodOption> methods,
        IReadOnlyDictionary<long, MethodDetails> configurations)
    {
        var fields = Stack();
        fields.Children.Add(Text(model is null ? EditionText.Get("AddSeller_f0d1e2f1") : model.Name, 16, true));

        var name = Entry(EditionText.Get("SellerName"), model?.Name ?? "");
        var alias = Entry(EditionText.Get("DisplayNameOrAlias"), model?.Alias ?? "");
        var code = Entry(EditionText.Get("SellerCode"), model?.Code ?? "");
        var customers = NumberEntry(EditionText.Get("CustomerCount"), Num(model?.Customers ?? 0));
        var available = methods.Where(x => !x.Archived || x.Id == model?.MethodId).Select(x => x.Id).ToArray();
        var method = Choice(available, x => methods.Single(m => m.Id == x).Label, model?.MethodId ?? available.FirstOrDefault());
        var status = Choice(Enum.GetValues<SellerStatus>(), State, model?.Status ?? SellerStatus.Active);
        status.SelectionChanged += (_, _) => vm.Editing();

        fields.Children.Add(Toolbar(Field(EditionText.Get("SellerName"), name), Field(EditionText.Get("DisplayNameOrAlias"), alias), Field(EditionText.Get("SellerCode"), code), Field(EditionText.Get("CustomerCount"), customers)));
        fields.Children.Add(Toolbar(Field(EditionText.Get("CommissionMethod"), method), Field(EditionText.Get("Status"), status)));
        var standards = Stack();
        fields.Children.Add(standards);
        long currentMethod = method.SelectedValue is long first ? first : 0;
        var entries = new List<StandardEditor>();
        var changedRates = new Dictionary<string, TextBox>(StringComparer.Ordinal);
        var resetRates = new HashSet<string>(StringComparer.Ordinal);
        void ShowStandards(long selected)
        {
            standards.Children.Clear();
            entries.Clear();
            changedRates.Clear();
            resetRates.Clear();
            if (!configurations.TryGetValue(selected, out var detail)) return;
            var saved = model?.ComponentDefaults?.ToDictionary(x => x.ComponentId, StringComparer.Ordinal);
            foreach (var rule in detail.Rules.Components ?? [])
            {
                var section = Stack();
                section.Children.Add(Heading(rule.DisplayName, 19));
                var label = EditionText.Get("ComponentSupervisorRate");
                bool legacy = rule.Type == ComponentType.PeriodCommission && rule.SupervisorPercent is null;
                string inherited = legacy ? "" : Num(rule.SupervisorPercent ?? 0);
                string initial = model?.SupervisorOverrides?.TryGetValue(rule.Id, out var rate) == true ? Num(rate) : inherited;
                var supervisor = NumberEntry(label, initial, true, 246);
                supervisor.TextChanged += (_, _) =>
                {
                    if (legacy && string.IsNullOrWhiteSpace(supervisor.Text))
                    {
                        changedRates.Remove(rule.Id);
                        resetRates.Add(rule.Id);
                        return;
                    }
                    resetRates.Remove(rule.Id);
                    changedRates[rule.Id] = supervisor;
                };
                var shareLine = Toolbar(Field(label, supervisor), Action(EditionText.Get("UseMethodRate"), () =>
                {
                    supervisor.Text = inherited;
                    changedRates.Remove(rule.Id);
                    resetRates.Add(rule.Id);
                    vm.Editing();
                }));
                section.Children.Add(shareLine);
                if (legacy) section.Children.Add(Secondary(EditionText.Get("LegacyRateHint")));
                if (!rule.HasSellerStandard)
                {
                    section.Children.Add(Secondary(EditionText.Get("ConvertLegacyProductInstructions")));
                    standards.Children.Add(Surface(section));
                    continue;
                }

                var stored = saved?.GetValueOrDefault(rule.Id);
                var legacyStandard = model?.MethodId == selected ? rule.LegacyStandard(selected, model.Standard) : null;
                var value = rule.ResolveStandard(stored, legacyStandard);
                var entry = CreateStandardEditor(rule, value
#if INTERNATIONAL_EDITION
                    , detail.Method.Currency
#endif
                );
                entries.Add(entry);
                var line = StandardFields(entry
#if INTERNATIONAL_EDITION
                    , detail.Method.Currency
#endif
                );
                if (rule.DefaultStandard is { } defaults)
                {
                    var defaultNote = Secondary(stored is null ? EditionText.Get("FollowingMethodDefault") : "");
                    entry.Amount.TextChanged += (_, _) => { entry.Reset = false; defaultNote.Text = ""; };
                    if (entry.Rate is not null)
                        entry.Rate.TextChanged += (_, _) => { entry.Reset = false; defaultNote.Text = ""; };
                    line.Children.Add(Action(EditionText.Get("UseConfiguredDefault"), () =>
                    {
                        var standard = defaults.SalesTarget ?? defaults.Reward!.Value;
#if INTERNATIONAL_EDITION
                        entry.Amount.Text = detail.Method.Currency.Number(standard);
#else
                        entry.Amount.Text = Num(standard);
#endif
                        if (entry.Rate is not null) entry.Rate.Text = Num(defaults.Rate);
                        entry.Reset = true;
                        defaultNote.Text = EditionText.Get("FollowingMethodDefault");
                        vm.Editing();
                    }));
                    line.Children.Add(defaultNote);
                }
                section.Children.Remove(shareLine);
                var grouped = Toolbar(line, shareLine);
                line.Margin = new Thickness(0,0,16,0);
                section.Children.Insert(1, grouped);
                if (rule.UsesRewardRate)
                {
                    string tiers = string.Join("   ·   ", rule.Recruitment.OrderBy(x => x.MinimumCount)
                        .Select(x => $"{Num(x.MinimumCount)} → {Num(x.Multiplier)}%"));
                    var description = Secondary($"{EditionText.Get("ProductTiersCaption")}   {tiers}");
                    description.TextWrapping = TextWrapping.Wrap;
                    section.Children.Add(description);
                }
                standards.Children.Add(Surface(section));
            }
        }
        ShowStandards(currentMethod);
        bool restoringSelection = false;
        method.SelectionChanged += (_, _) =>
        {
            if (restoringSelection || method.SelectedValue is not long selected || selected == currentMethod) return;
            if ((changedRates.Count > 0 || resetRates.Count > 0 || entries.Any(x => x.Changed || x.Reset)) && !Confirm(EditionText.Get("DiscardComponentEdits")))
            {
                restoringSelection = true;
                method.SelectedValue = currentMethod;
                restoringSelection = false;
                return;
            }
            currentMethod = selected;
            ShowStandards(currentMethod);
            vm.Editing();
        };

        if (available.Length == 0) fields.Children.Add(Secondary(EditionText.Get("CreateACommissionMethodInBaseSettingsFirst")));
        var actions = Toolbar();
        if (available.Length > 0)
        {
            savePage = async () =>
            {
                long selected = Selected<long>(method);
#if INTERNATIONAL_EDITION
                var currency = configurations[selected].Method.Currency;
#endif
                var values = entries.Where(x => !x.Reset && (x.Changed
                    || x.Rule.DefaultStandard is null && !EntryHasSavedValue(x.Rule.Id))).Select(x => ReadStandard(x, false
#if INTERNATIONAL_EDITION
                    , currency
#endif
                    )!).ToArray();

                bool EntryHasSavedValue(string componentId) =>
                    model?.ComponentDefaults?.Any(x => x.ComponentId == componentId) == true;

                var value = new SellerDetails(model?.Id ?? 0, name.Text, alias.Text, code.Text, (int)Whole(customers, int.MaxValue),
                    Selected<SellerStatus>(status), selected,
                    model?.MethodId == selected ? model.Standard : new StandardValues(1, 0, 0, 0))
                {
                    ComponentDefaults = values,
                    SupervisorOverrides = changedRates.ToDictionary(x => x.Key, x => ReadNumber(x.Value)),
                    ResetSupervisorOverrides = resetRates.ToArray(),
                    ResetComponentDefaults = entries.Where(x => x.Reset).Select(x => x.Rule.Id).ToArray(),
                    ExpectedMethodVersion = configurations[selected].Method.VersionId
                };
                sellerId = await vm.Store.SaveSeller(value);
                newSeller = false;
                vm.Persisted();
                await Navigate(Screen.Sellers, false);
            };
            actions.Children.Add(Action(EditionText.Get("SaveSeller"), savePage, true));
        }
        if (model is not null)
            actions.Children.Add(Action(EditionText.Get("SellerHistory"), async () =>
            {
                if (vm.Dirty && !Discard()) return;
                historySellerId = model.Id;
                await Navigate(Screen.History, false);
            }));
        fields.Children.Add(actions);
        return Surface(fields);
    }

    private sealed record SellerListRow(SellerDetails Seller)
    {
        public string Name => Seller.Name;
        public string Alias => Seller.Alias;
        public string Code => Seller.Code;
        public string Customers => Num(Seller.Customers);
        public string Status => State(Seller.Status);
    }
}
