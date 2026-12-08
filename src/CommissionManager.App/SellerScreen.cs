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
        var filter = Entry("جستجوی نام یا کد", sellerSearch, false);
        var states = Choice(new[] { -1, 0, 1, 2 }, x => x < 0 ? "همه وضعیت‌ها" : State((SellerStatus)x), sellerFilter);
        var table = Table(Array.Empty<SellerListRow>(), ("نام فروشنده", "Name"), ("نام شغلی", "Alias"),
            ("کد فروشنده", "Code"), ("مشتریان", "Customers"), ("وضعیت", "Status"));
        table.Height = 230;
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
        root.Children.Add(Toolbar(Field("جستجوی نام یا کد", filter), Field("وضعیت", states),
            Action("فروشنده جدید", async () =>
            {
                if (vm.Dirty && !Discard()) return;
                newSeller = true;
                sellerId = 0;
                await Navigate(Screen.Sellers, false);
            }, true), Action("باز کردن فروشنده", Open)));
        root.Children.Add(Surface(table, new Thickness(0)));
        if (selected is not null || newSeller || sellers.Count == 0)
        {
            var configurations = new Dictionary<long, MethodDetails>();
            foreach (var method in methods.Where(x => !x.Archived || x.Id == selected?.MethodId))
                configurations[method.Id] = await vm.Store.Method(method.Id);
            root.Children.Add(SellerForm(selected, methods, configurations));
        }
        else root.Children.Add(Secondary("برای ویرایش یا مشاهده تاریخچه، یک فروشنده را باز کنید."));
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
        fields.Children.Add(Text(model is null ? "ثبت فروشنده" : model.Name, 16, true));

        var name = Entry("نام فروشنده", model?.Name ?? "");
        var alias = Entry("نام شغلی", model?.Alias ?? "");
        var code = Entry("کد فروشنده", model?.Code ?? "");
        var customers = NumberEntry("تعداد مشتریان", Num(model?.Customers ?? 0));
        var available = methods.Where(x => !x.Archived || x.Id == model?.MethodId).Select(x => x.Id).ToArray();
        var method = Choice(available, x => methods.Single(m => m.Id == x).Label, model?.MethodId ?? available.FirstOrDefault());
        var status = Choice(Enum.GetValues<SellerStatus>(), State, model?.Status ?? SellerStatus.Active);
        status.SelectionChanged += (_, _) => vm.Editing();

        fields.Children.Add(Toolbar(Field("نام فروشنده", name), Field("نام شغلی", alias), Field("کد فروشنده", code), Field("تعداد مشتریان", customers)));
        fields.Children.Add(Toolbar(Field("روش پورسانت", method), Field("وضعیت", status)));
        var standards = Stack();
        fields.Children.Add(standards);
        var controls = new Dictionary<long, (StackPanel Panel, List<(MethodComponent Rule, TextBox Amount, TextBox? Rate)> Entries)>();
        void ShowStandards()
        {
            standards.Children.Clear();
            if (method.SelectedValue is not long selected || !configurations.TryGetValue(selected, out var detail)) return;
            if (!controls.TryGetValue(selected, out var cached))
            {
                cached = (Stack(), []);
                controls.Add(selected, cached);
                foreach (var rule in detail.Rules.Components ?? [])
                {
                    if (rule.Type == ComponentType.ProductSales) continue;
                    var saved = model?.ComponentDefaults?.FirstOrDefault(x => x.ComponentId == rule.Id);
                    bool sameLegacy = model?.MethodId == selected && rule.Id == MethodComponent.LegacyId(selected, rule.Type);
                    var current = model?.Standard;
                    var amount = rule.Type switch
                    {
                        ComponentType.PeriodCommission => saved?.SalesTarget ?? (sameLegacy ? current?.SalesTarget : null),
                        ComponentType.RetailRecruitmentReward => saved?.Reward ?? (sameLegacy ? current?.RetailReward : null),
                        _ => saved?.Reward ?? (sameLegacy ? current?.WholesaleReward : null)
                    };
                    decimal? rate = saved?.Rate ?? (sameLegacy ? current?.Rate : null);
                    bool sales = rule.Type == ComponentType.PeriodCommission;
                    cached.Entries.Add((rule,
                        NumberEntry(sales ? "مبلغ استاندارد فروش (ریال)" : "پاداش استاندارد (ریال)", amount is long value ? Num(value) : ""),
                        sales ? NumberEntry("درصد پورسانت استاندارد", rate is decimal percent ? Num(percent) : "", fraction: true) : null));
                }
                if (cached.Entries.Count == 0) cached.Panel.Children.Add(Secondary("این روش مقادیر استاندارد وابسته به فروشنده ندارد."));
                foreach (var entry in cached.Entries)
                {
                    var line = Toolbar(Secondary(entry.Rule.DisplayName),
                        Field(entry.Rate is null ? "پاداش استاندارد (ریال)" : "مبلغ استاندارد فروش (ریال)", entry.Amount));
                    if (entry.Rate is not null) line.Children.Add(Field("درصد پورسانت استاندارد", entry.Rate));
                    cached.Panel.Children.Add(line);
                }
            }
            standards.Children.Add(cached.Panel);
        }
        ShowStandards();
        method.SelectionChanged += (_, _) => { ShowStandards(); vm.Editing(); };

        if (available.Length == 0) fields.Children.Add(Secondary("ابتدا یک روش پورسانت در تنظیمات پایه ایجاد کنید."));
        var actions = Toolbar();
        if (available.Length > 0)
        {
            savePage = async () =>
            {
                long selected = Selected<long>(method);
                var values = controls[selected].Entries.Select(x => x.Rate is TextBox rate
                    ? new ComponentStandard(x.Rule.Id, Whole(x.Amount), ReadNumber(rate))
                    : new ComponentStandard(x.Rule.Id, Reward: Whole(x.Amount))).ToArray();
                ComponentStandard? Legacy(ComponentType type) => values.FirstOrDefault(x => x.ComponentId == MethodComponent.LegacyId(selected, type));
                var sales = Legacy(ComponentType.PeriodCommission);
                var standard = new StandardValues(sales?.SalesTarget ?? 1, sales?.Rate ?? 0,
                    Legacy(ComponentType.RetailRecruitmentReward)?.Reward ?? 0, Legacy(ComponentType.WholesaleRecruitmentReward)?.Reward ?? 0);
                var value = new SellerDetails(model?.Id ?? 0, name.Text, alias.Text, code.Text, (int)Whole(customers, int.MaxValue),
                    Selected<SellerStatus>(status), selected, standard) { ComponentDefaults = values };
                sellerId = await vm.Store.SaveSeller(value);
                newSeller = false;
                vm.Persisted();
                await Navigate(Screen.Sellers, false);
            };
            actions.Children.Add(Action("ذخیره فروشنده", savePage, true));
        }
        if (model is not null)
            actions.Children.Add(Action("تاریخچه فروشنده", async () =>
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
