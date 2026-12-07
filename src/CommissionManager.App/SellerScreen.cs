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
            root.Children.Add(SellerForm(selected, methods));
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

    private UIElement SellerForm(SellerDetails? model, IReadOnlyList<MethodOption> methods)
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
        method.SelectionChanged += (_, _) => vm.Editing();
        status.SelectionChanged += (_, _) => vm.Editing();

        var target = NumberEntry("مبلغ استاندارد فروش (ریال)", model is null ? "" : Num(model.Standard.SalesTarget));
        var rate = NumberEntry("درصد پورسانت استاندارد", model is null ? "" : Num(model.Standard.Rate), fraction: true);
        var retail = NumberEntry("پاداش استاندارد خرده‌فروش (ریال)", Num(model?.Standard.RetailReward ?? 0));
        var wholesale = NumberEntry("پاداش استاندارد عمده‌فروش (ریال)", Num(model?.Standard.WholesaleReward ?? 0));
        fields.Children.Add(Toolbar(Field("نام فروشنده", name), Field("نام شغلی", alias), Field("کد فروشنده", code), Field("تعداد مشتریان", customers)));
        fields.Children.Add(Toolbar(Field("روش پورسانت", method), Field("وضعیت", status),
            Field("مبلغ استاندارد فروش (ریال)", target), Field("درصد پورسانت استاندارد", rate),
            Field("پاداش استاندارد خرده‌فروش (ریال)", retail), Field("پاداش استاندارد عمده‌فروش (ریال)", wholesale)));

        if (available.Length == 0) fields.Children.Add(Secondary("ابتدا یک روش پورسانت در تنظیمات پایه ایجاد کنید."));
        var actions = Toolbar();
        if (available.Length > 0)
        {
            savePage = async () =>
            {
                var value = new SellerDetails(model?.Id ?? 0, name.Text, alias.Text, code.Text, (int)Whole(customers, int.MaxValue),
                    Selected<SellerStatus>(status), Selected<long>(method), Standard(target, rate, retail, wholesale));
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

    private static StandardValues Standard(TextBox target, TextBox rate, TextBox retail, TextBox wholesale) =>
        new(Whole(target), ReadNumber(rate), Whole(retail), Whole(wholesale));

    private sealed record SellerListRow(SellerDetails Seller)
    {
        public string Name => Seller.Name;
        public string Alias => Seller.Alias;
        public string Code => Seller.Code;
        public string Customers => Num(Seller.Customers);
        public string Status => State(Seller.Status);
    }
}
