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
        root.Children.Add(PeriodToolbar(all, period?.Id, Screen.Periods, Action("دوره جدید", async () =>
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
            root.Children.Add(Toolbar(Secondary(PersianDates.Period(period)), Action("ویرایش مشخصات دوره", async () =>
            {
                if (vm.Dirty && !Discard()) return;
                performanceEdit = false;
                await Navigate(Screen.Periods, false);
            })));
        else
            root.Children.Add(Surface(Text($"{PersianDates.Period(period)}   ·   {PersianDates.Date(period.Start)} تا {PersianDates.Date(period.End)}   ·   نهایی", 15, true)));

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
        int[] years = periods.Select(x => x.Year).Distinct().OrderByDescending(x => x).Prepend(0).ToArray();
        var year = Choice(years, y => y == 0 ? "همه سال‌ها" : YearLabel(y), currentPeriod?.Year ?? 0);
        var month = Choice(Enumerable.Range(0, 13), m => m == 0 ? "همه ماه‌ها" : PersianDates.Months[m - 1], currentPeriod?.Month ?? 0);
        var campaign = new ComboBox { MinWidth = 235, MaxWidth = 410, MinHeight = 32,
            SelectedValuePath = nameof(Option<long>.Value), DisplayMemberPath = nameof(Option<long>.Label) };
        void Filter()
        {
            int y = year.SelectedValue is int a ? a : 0;
            int m = month.SelectedValue is int b ? b : 0;
            var options = periods.Where(p => (y == 0 || p.Year == y) && (m == 0 || p.Month == m))
                .Select(p => new Option<long>(p.Id, $"{PersianDates.Period(p)} · {State(p)}")).ToArray();
            campaign.ItemsSource = options;
            campaign.SelectedValue = options.Any(x => x.Value == selected) ? selected : options.FirstOrDefault()?.Value;
        }
        Filter();
        year.SelectionChanged += (_, _) => Filter();
        month.SelectionChanged += (_, _) => Filter();
        return Toolbar([Field("سال", year), Field("ماه", month), Field("دوره فروش", campaign), Action("نمایش دوره", async () =>
        {
            if (vm.Dirty && !Discard()) return;
            periodId = Selected<long>(campaign, "ابتدا یک دوره فروش ایجاد یا انتخاب کنید.");
            newPeriod = false;
            performanceEdit = false;
            participantId = 0;
            await Navigate(next, false);
        }), .. extra]);
    }

    private UIElement PeriodForm(PeriodDetails? period)
    {
        var form = Stack();
        form.Children.Add(Text(period is null ? "ثبت دوره فروش" : $"مشخصات دوره · {State(period)}", 16, true));
        var campaign = Entry("نام طرح", period?.Campaign ?? "");
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        var start = Entry("تاریخ شروع", PersianDates.Date(period?.Start ?? today));
        var end = Entry("تاریخ پایان", PersianDates.Date(period?.End ?? today));
        var notes = Entry("توضیحات اختیاری", period?.Notes ?? "", true, 330);
        form.Children.Add(Toolbar(Field("نام طرح", campaign), Field("شروع (سال/ماه/روز)", start),
            Field("پایان (سال/ماه/روز)", end), Field("توضیحات اختیاری", notes)));

        async Task Save()
        {
            if (!PersianDates.TryDate(start.Text, out var from) || !PersianDates.TryDate(end.Text, out var until))
                throw new BusinessException("تاریخ شمسی را به شکل ۱۴۰۵/۰۹/۱۵ وارد کنید.");
            var (year, month) = PersianDates.YearMonth(from);
            periodId = await vm.Store.SavePeriod(new PeriodDetails(period?.Id ?? 0, year, month, campaign.Text, from, until, notes.Text));
            newPeriod = false;
            vm.Persisted();
            await Navigate(Screen.Periods, false);
        }
        savePage = Save;
        foreach (var field in new[] { campaign, start, end, notes })
            field.GotKeyboardFocus += (_, _) => savePage = Save;
        form.Children.Add(Toolbar(Action("ذخیره دوره", Save, true)));
        return Surface(form);
    }

    private async Task<UIElement> Participation(PeriodDetails period, IReadOnlyList<Participant> participants)
    {
        var all = Stack();
        var table = Table(participants.Select(x => new PerformanceListRow(x)).ToArray(),
            ("فروشنده", "Name"), ("روش و نسخه", "Method"), ("فروش (ریال)", "Sales"), ("فاکتور", "Invoices"),
            ("خرده‌فروش", "Retail"), ("عمده‌فروش", "Wholesale"));
        table.Height = 225;
        var buttons = Toolbar();
        var part = participants.FirstOrDefault(x => x.Id == participantId);
        if (part is not null) table.SelectedItem = ((IEnumerable<PerformanceListRow>)table.ItemsSource).First(x => x.Model.Id == part.Id);
        all.Children.Add(Text($"فروشندگان دوره ({Num(participants.Count)})", 17, true));
        all.Children.Add(buttons);
        all.Children.Add(Surface(table, new Thickness(0)));

        async Task OpenReport()
        {
            var selected = table.SelectedItem as PerformanceListRow;
            if (selected is null) throw new BusinessException("یک فروشنده از جدول انتخاب کنید.");
            if (vm.Dirty && !Discard()) return;
            participantId = selected.Model.Id;
            await Navigate(Screen.SellerReport, false);
        }

        buttons.Children.Add(Action("گزارش فروشنده", OpenReport));
        buttons.Children.Add(Action("گزارش مسئول فروش", () => Navigate(Screen.Supervisor)));
        if (period.Status == PeriodStatus.Finalized)
        {
            var reason = Entry("دلیل اصلاح", "", false, 270);
            all.Children.Add(Toolbar(Field("دلیل اصلاح", reason), Action("ایجاد نسخه اصلاحی", async () =>
            {
                if (!Confirm("پیش‌نویس اصلاحی از این دوره ایجاد شود؟")) return;
                periodId = await vm.Store.RevisePeriod(period.Id, reason.Text);
                participantId = 0;
                vm.Persisted("پیش‌نویس اصلاحی ایجاد شد.");
                await Navigate(Screen.Periods, false);
            })));
            table.MouseDoubleClick += async (_, _) => await vm.Execute(OpenReport);
            return all;
        }

        var sellers = (await vm.Store.Sellers()).Where(x => x.Status == SellerStatus.Active &&
            participants.All(p => p.SellerId != x.Id)).ToArray();
        var candidates = Choice(sellers.Select(x => x.Id), id => sellers.Single(x => x.Id == id).Name, sellers.FirstOrDefault()?.Id ?? 0L);
        if (sellers.Length > 0)
        {
            all.Children.Add(Toolbar(Field("فروشنده فعال", candidates), Action("افزودن فروشنده", () => Add([Selected<long>(candidates)])),
                Action("کپی تنظیمات همه فروشندگان فعال", () => Add(null))));
        }
        async Task Add(IReadOnlyCollection<long>? ids)
        {
            if (vm.Dirty && !Discard()) return;
            int count = await vm.Store.AddParticipants(period.Id, ids);
            vm.Persisted($"{Num(count)} فروشنده به دوره اضافه شد.");
            await Navigate(Screen.Periods, false);
        }
        async Task Edit()
        {
            if (table.SelectedItem is not PerformanceListRow row)
                throw new BusinessException("یک فروشنده از جدول انتخاب کنید.");
            if (vm.Dirty && !Discard()) return;
            participantId = row.Model.Id;
            performanceEdit = true;
            await Navigate(Screen.Periods, false);
        }
        table.MouseDoubleClick += async (_, _) => await vm.Execute(Edit);
        buttons.Children.Add(Action("ویرایش عملکرد", Edit, true));
        buttons.Children.Add(Action("حذف مشارکت", async () =>
        {
            if (table.SelectedItem is not PerformanceListRow row)
                throw new BusinessException("یک فروشنده از جدول انتخاب کنید.");
            if (vm.Dirty && !Discard()) return;
            if (!Confirm("عملکرد این فروشنده از پیش‌نویس حذف شود؟")) return;
            await vm.Store.RemoveParticipant(period.Id, row.Model.Id);
            participantId = 0;
            performanceEdit = false;
            vm.Persisted("مشارکت حذف شد.");
            await Navigate(Screen.Periods, false);
        }));
        buttons.Children.Add(Action("نهایی‌سازی دوره", async () =>
        {
            if (vm.Dirty) throw new BusinessException("ابتدا تغییرات فرم‌ها را ذخیره کنید.");
            if (!Confirm("دوره نهایی و قفل شود؟ برای اصلاح بعدی یک نسخه جداگانه ایجاد می‌شود.")) return;
            await vm.Store.FinalizePeriod(period.Id);
            performanceEdit = false;
            vm.Persisted("دوره نهایی و قفل شد.");
            await Navigate(Screen.Periods, false);
        }));
        if (performanceEdit && part is not null) all.Children.Add(PerformanceForm(part));
        return all;
    }

    private UIElement PerformanceForm(Participant model)
    {
        var children = Stack();
        children.Children.Add(Text($"عملکرد دوره · {model.Name} ({model.Code})", 16, true));
        var sales = NumberEntry("مبلغ فروش (ریال)", Num(model.Input.Sales));
        var customers = NumberEntry("تعداد مشتریان دوره", Num(model.Input.Customers));
        var invoices = NumberEntry("تعداد فاکتور نهایی", Num(model.Input.Invoices));
        var retailCount = NumberEntry("خرده‌فروش جذب یا فعال‌شده", Num(model.Input.RetailCount));
        var wholesaleCount = NumberEntry("عمده‌فروش جذب یا فعال‌شده", Num(model.Input.WholesaleCount));
        children.Children.Add(Toolbar(Field("مبلغ فروش (ریال)", sales), Field("مشتریان دوره", customers), Field("فاکتور نهایی", invoices),
            Field("خرده‌فروش جذب یا فعال‌شده", retailCount), Field("عمده‌فروش جذب یا فعال‌شده", wholesaleCount)));
        children.Children.Add(Secondary("تنظیمات محاسبه دوره · فقط خواندنی"));
        children.Children.Add(Toolbar(
            AssignedField("نسخه روش دوره", $"{model.Method} · نسخه {Num(model.MethodVersion)}", false),
            AssignedField("فروش استاندارد دوره (ریال)", Num(model.Standard.SalesTarget)),
            AssignedField("درصد استاندارد دوره", Num(model.Standard.Rate)),
            AssignedField("پاداش استاندارد خرده‌فروش (ریال)", Num(model.Standard.RetailReward)),
            AssignedField("پاداش استاندارد عمده‌فروش (ریال)", Num(model.Standard.WholesaleReward))));

        async Task Save()
        {
            var input = new PerformanceInput(Whole(sales), (int)Whole(customers, int.MaxValue), (int)Whole(invoices, int.MaxValue),
                (int)Whole(retailCount, int.MaxValue), (int)Whole(wholesaleCount, int.MaxValue));
            await vm.Store.SavePerformance(model.PeriodId, model.Id, input);
            vm.Persisted("عملکرد دوره ذخیره شد.");
            await Navigate(Screen.Periods, false);
        }
        savePage = Save;
        foreach (var field in new[] { sales, customers, invoices, retailCount, wholesaleCount })
            field.GotKeyboardFocus += (_, _) => savePage = Save;
        children.Children.Add(Toolbar(Action("ذخیره عملکرد", Save, true)));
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

    private sealed record PerformanceListRow(Participant Model)
    {
        public string Name => Model.Name;
        public string Method => $"{Model.Method} · {Num(Model.MethodVersion)}";
        public string Sales => Num(Model.Input.Sales);
        public string Invoices => Num(Model.Input.Invoices);
        public string Retail => Num(Model.Input.RetailCount);
        public string Wholesale => Num(Model.Input.WholesaleCount);
    }
}
