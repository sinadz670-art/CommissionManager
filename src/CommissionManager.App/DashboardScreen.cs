using System.Windows;
using System.Windows.Controls;
using CommissionManager.Application;
using CommissionManager.Domain;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.WPF;
using SkiaSharp;

namespace CommissionManager.App;

public partial class MainWindow
{
    private async Task<UIElement> Dashboard()
    {
        var root = Stack();
        var periods = await vm.Store.Periods();
        var period = PickPeriod(periods);
        root.Children.Add(PeriodToolbar(periods, period?.Id, Screen.Dashboard));
        root.Children.Add(Toolbar(Action(EditionText.Get("NewSalesPeriod"), () => Navigate(Screen.Periods), true),
            Action(EditionText.Get("ManageSellers"), () => Navigate(Screen.Sellers)), Action(EditionText.Get("CommissionMethods"), () => Navigate(Screen.Methods))));
        int active = (await vm.Store.Sellers()).Count(x => x.Status == SellerStatus.Active);
        if (period is null)
        {
            var empty = Stack();
            empty.Children.Add(Text(EditionText.Get("NoSalesPeriodsYet"), 18, true));
            empty.Children.Add(Secondary(EditionText.Get("CreateAPeriodAndEnterPerformanceToSeeSalesAndPayouts")));
            empty.Children.Add(Secondary($"{EditionText.Get("ActiveSellers")}{Num(active)}"));
            root.Children.Add(Surface(empty));
            return Scroller(root);
        }

        var report = await vm.Store.Report(period.Id);
#if INTERNATIONAL_EDITION
        root.Children.Add(Secondary($"{EditionDates.Period(period)} · {State(period)} · Amounts in {period.Currency.Code}"));
        CurrencyDefinition currency = period.Currency;
        Border MonetaryMetric(string title, decimal? value) => Metric(title, Money(currency, value));
        var measures = Toolbar(MonetaryMetric("Period sales", report.HasAmbiguousSales ? null : report.Sales), MonetaryMetric("Seller commissions", report.Commission),
            MonetaryMetric("Retail recruitment reward", report.Retail), MonetaryMetric("Wholesale recruitment reward", report.Wholesale),
            MonetaryMetric("Supervisor commission", report.Supervisor), MonetaryMetric("Total payable", report.TotalPayable), Metric("Active sellers", Num(active)));
#else
        root.Children.Add(Secondary($"{EditionDates.Period(period)} · {State(period)} · همه مبالغ به ریال"));
        var measures = Toolbar(Metric("فروش دوره", report.HasAmbiguousSales ? null : report.Sales), Metric("پورسانت فروشندگان", report.Commission),
            Metric("پاداش خرده‌فروش", report.Retail), Metric("پاداش عمده‌فروش", report.Wholesale),
            Metric("پورسانت مسئول فروش", report.Supervisor), Metric("کل مزایای قابل پرداخت", report.TotalPayable), Metric("فروشندگان فعال", active));
#endif
        root.Children.Add(measures);
#if INTERNATIONAL_EDITION
        if (report.HasProducts) measures.Children.Add(MonetaryMetric("Product Sales rewards", report.ProductSales));
#else
        if (report.HasProducts) measures.Children.Add(Metric("پاداش فروش کالایی", report.ProductSales));
#endif
        if (report.HasAmbiguousSales)
            root.Children.Add(Secondary(EditionText.Get("PeriodSalesAreUnavailableBecauseSalesComponentsMayOverlap")));

        if (report.Sellers.Count > 0)
        {
            var top = report.Sellers.Where(x => x.SalesForDashboard.HasValue).OrderByDescending(x => x.SalesForDashboard).Take(12).ToArray();
            if (top.Length > 0)
#if INTERNATIONAL_EDITION
                root.Children.Add(BuildChart($"Reported sales by seller ({currency.Code})", currency, top.Select(x => x.Seller.Code).ToArray(),
#else
                root.Children.Add(BuildChart("فروش فروشندگان با مبلغ مشخص (ریال)", top.Select(x => x.Seller.Code).ToArray(),
#endif
                    top.Select(x => (decimal)x.SalesForDashboard!.Value).ToArray()));
            string[] categories = [EditionText.Get("Commission"), EditionText.Get("Retail"), EditionText.Get("Wholesale"), EditionText.Get("Supervisor")];
            decimal[] amounts = [report.Commission ?? 0, report.Retail, report.Wholesale, report.Supervisor ?? 0];
#if INTERNATIONAL_EDITION
            root.Children.Add(BuildChart($"Payouts by component type ({currency.Code})", currency, report.HasProducts ? [.. categories, "Product Sales Reward"] : categories,
#else
            root.Children.Add(BuildChart("ترکیب مزایای دوره (ریال)", report.HasProducts ? [.. categories, "فروش کالایی"] : categories,
#endif
                report.HasProducts ? [.. amounts, report.ProductSales] : amounts));
            root.Children.Add(Text(EditionText.Get("SellerPerformanceComparison"), 16, true));
            var rows = report.Sellers.Select(x => new DashboardRow(x)).ToArray();
            var comparison = Table(rows, (EditionText.Get("Seller"), "Seller"), (EditionText.Get("Sales"), "Sales"), (EditionText.Get("Commission_9f81ba54"), "Commission"), (EditionText.Get("TotalBenefits"), "Benefits"));
            comparison.Height = Math.Clamp(rows.Length * 34 + 45, 95, 240);
            root.Children.Add(Surface(comparison, new Thickness(0)));
        }
        else root.Children.Add(Secondary(EditionText.Get("NoSellerPerformanceHasBeenRecordedForThisPeriod")));

        root.Children.Add(Text(EditionText.Get("RecentPeriods"), 16, true));
        var superseded = periods.Where(x => x.Status == PeriodStatus.Finalized && x.PreviousPeriodId.HasValue)
            .Select(x => x.PreviousPeriodId!.Value).ToHashSet();
        foreach (var entry in periods.Where(x => !superseded.Contains(x.Id)).Take(5))
            root.Children.Add(Toolbar(Action($"{EditionDates.Period(entry)} · {State(entry)}", async () =>
            {
                periodId = entry.Id;
                await Navigate(Screen.Dashboard, false);
            })));
        return Scroller(root);
    }

#if INTERNATIONAL_EDITION
    private static Border Metric(string label, string value)
#else
    private static Border Metric(string label, decimal? value)
#endif
    {
        var text = Stack();
        text.MinWidth = 161;
        text.Children.Add(Secondary(label));
#if INTERNATIONAL_EDITION
        text.Children.Add(Text(value, 21, true));
#else
        text.Children.Add(Text(Num(value), 21, true));
#endif
        var metric = Surface(text, new Thickness(11, 8, 11, 9));
        metric.Margin = new Thickness(0, 5, 7, 5);
        return metric;
    }

#if INTERNATIONAL_EDITION
    private UIElement BuildChart(string title, CurrencyDefinition currency, string[] labels, decimal[] amounts)
#else
    private UIElement BuildChart(string title, string[] labels, decimal[] amounts)
#endif
    {
        var box = Stack();
        box.Children.Add(Text(title, 15, true));
        bool dark = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme() == Wpf.Ui.Appearance.ApplicationTheme.Dark;
        var ink = new SolidColorPaint(dark ? SKColor.Parse("#D7E0EF") : SKColor.Parse("#3D5165")) { SKTypeface = SKTypeface.FromFamilyName("Segoe UI") };
        var gridInk = new SolidColorPaint(dark ? SKColor.Parse("#3D4651") : SKColor.Parse("#DAE2EA"));
        var chartBackground = dark ? SKColor.Parse("#252525") : SKColor.Parse("#FFFFFF");
        var chart = new CartesianChart
        {
            Height = 190,
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(chartBackground.Red, chartBackground.Green, chartBackground.Blue)),
#if INTERNATIONAL_EDITION
            Series = [new ColumnSeries<double> { Name = title, Values = amounts.Select(x => (double)currency.Major(x)).ToArray(),
#else
            Series = [new ColumnSeries<double> { Name = title, Values = amounts.Select(x => (double)x).ToArray(),
#endif
                Fill = new SolidColorPaint(SKColor.Parse("#2B7799")), MaxBarWidth = 28 }],
            XAxes = [new Axis { Labels = labels, TextSize = 12, LabelsPaint = ink }],
#if INTERNATIONAL_EDITION
            YAxes = [new Axis { MinLimit = 0, TextSize = 11, LabelsPaint = ink, SeparatorsPaint = gridInk, Labeler = x => double.IsFinite(x) ? x.ToString($"N{currency.Decimals}", System.Globalization.CultureInfo.InvariantCulture) : "" }],
#else
            YAxes = [new Axis { MinLimit = 0, TextSize = 11, LabelsPaint = ink, SeparatorsPaint = gridInk, Labeler = x => double.IsFinite(x) ? x.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) : "" }],
#endif
            AnimationsSpeed = TimeSpan.Zero,
            FlowDirection = FlowDirection.LeftToRight
        };
        NavigationLabel(chart, title);
        box.Children.Add(chart);
        return Surface(box);
    }

    private sealed record DashboardRow(SellerReport Model)
    {
        public string Seller => Model.Seller.Name;
#if INTERNATIONAL_EDITION
        public string Sales => Money(Model.Period.Currency, Model.SalesForDashboard, true);
        public string Commission => Money(Model.Period.Currency, Model.Calculation.Commission, true);
        public string Benefits => Money(Model.Period.Currency, Model.Calculation.Benefits, true);
#else
        public string Sales => Num(Model.SalesForDashboard);
        public string Commission => Num(Model.Calculation.Commission);
        public string Benefits => Num(Model.Calculation.Benefits);
#endif
    }
}
