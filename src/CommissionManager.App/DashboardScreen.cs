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
        root.Children.Add(Toolbar(Action("ثبت دوره فروش", () => Navigate(Screen.Periods), true),
            Action("مدیریت فروشندگان", () => Navigate(Screen.Sellers)), Action("روش‌های پورسانت", () => Navigate(Screen.Methods))));
        int active = (await vm.Store.Sellers()).Count(x => x.Status == SellerStatus.Active);
        if (period is null)
        {
            var empty = Stack();
            empty.Children.Add(Text("دوره فروشی ثبت نشده است", 18, true));
            empty.Children.Add(Secondary("پس از ثبت دوره و عملکرد، جمع فروش و مزایای دوره در اینجا نمایش داده می‌شود."));
            empty.Children.Add(Secondary($"فروشندگان فعال · {Num(active)}"));
            root.Children.Add(Surface(empty));
            return Scroller(root);
        }

        var report = await vm.Store.Report(period.Id);
        root.Children.Add(Secondary($"{PersianDates.Period(period)} · {State(period)} · همه مبالغ به ریال"));
        var measures = Toolbar(Metric("فروش دوره", report.HasAmbiguousSales ? null : report.Sales), Metric("پورسانت فروشندگان", report.Commission),
            Metric("پاداش خرده‌فروش", report.Retail), Metric("پاداش عمده‌فروش", report.Wholesale),
            Metric("پورسانت مسئول فروش", report.Supervisor), Metric("کل مزایای قابل پرداخت", report.TotalPayable), Metric("فروشندگان فعال", active));
        root.Children.Add(measures);
        if (report.HasProducts) measures.Children.Add(Metric("پاداش فروش کالایی", report.ProductSales));
        if (report.HasAmbiguousSales)
            root.Children.Add(Secondary("جمع فروش دوره به‌دلیل احتمال هم‌پوشانی مبالغ مؤلفه‌های پورسانت نمایش داده نمی‌شود."));

        if (report.Sellers.Count > 0)
        {
            var top = report.Sellers.Where(x => x.SalesForDashboard.HasValue).OrderByDescending(x => x.SalesForDashboard).Take(12).ToArray();
            if (top.Length > 0)
                root.Children.Add(BuildChart("فروش فروشندگان با مبلغ مشخص (ریال)", top.Select(x => x.Seller.Code).ToArray(),
                    top.Select(x => (decimal)x.SalesForDashboard!.Value).ToArray()));
            string[] categories = ["پورسانت", "خرده‌فروش", "عمده‌فروش", "مسئول فروش"];
            decimal[] amounts = [report.Commission ?? 0, report.Retail, report.Wholesale, report.Supervisor ?? 0];
            root.Children.Add(BuildChart("ترکیب مزایای دوره (ریال)", report.HasProducts ? [.. categories, "فروش کالایی"] : categories,
                report.HasProducts ? [.. amounts, report.ProductSales] : amounts));
            root.Children.Add(Text("مقایسه عملکرد فروشندگان", 16, true));
            var rows = report.Sellers.Select(x => new DashboardRow(x)).ToArray();
            var comparison = Table(rows, ("فروشنده", "Seller"), ("فروش (ریال)", "Sales"), ("پورسانت (ریال)", "Commission"), ("جمع مزایا (ریال)", "Benefits"));
            comparison.Height = Math.Clamp(rows.Length * 34 + 45, 95, 240);
            root.Children.Add(Surface(comparison, new Thickness(0)));
        }
        else root.Children.Add(Secondary("هنوز عملکرد فروشنده‌ای برای این دوره ثبت نشده است."));

        root.Children.Add(Text("دوره‌های اخیر", 16, true));
        var superseded = periods.Where(x => x.Status == PeriodStatus.Finalized && x.PreviousPeriodId.HasValue)
            .Select(x => x.PreviousPeriodId!.Value).ToHashSet();
        foreach (var entry in periods.Where(x => !superseded.Contains(x.Id)).Take(5))
            root.Children.Add(Toolbar(Action($"{PersianDates.Period(entry)} · {State(entry)}", async () =>
            {
                periodId = entry.Id;
                await Navigate(Screen.Dashboard, false);
            })));
        return Scroller(root);
    }

    private static Border Metric(string label, decimal? value)
    {
        var text = Stack();
        text.MinWidth = 161;
        text.Children.Add(Secondary(label));
        text.Children.Add(Text(Num(value), 21, true));
        var metric = Surface(text, new Thickness(11, 8, 11, 9));
        metric.Margin = new Thickness(0, 5, 7, 5);
        return metric;
    }

    private UIElement BuildChart(string title, string[] labels, decimal[] amounts)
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
            Series = [new ColumnSeries<double> { Name = title, Values = amounts.Select(x => (double)x).ToArray(),
                Fill = new SolidColorPaint(SKColor.Parse("#2B7799")), MaxBarWidth = 28 }],
            XAxes = [new Axis { Labels = labels, TextSize = 12, LabelsPaint = ink }],
            YAxes = [new Axis { MinLimit = 0, TextSize = 11, LabelsPaint = ink, SeparatorsPaint = gridInk, Labeler = x => double.IsFinite(x) ? x.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) : "" }],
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
        public string Sales => Num(Model.SalesForDashboard);
        public string Commission => Num(Model.Calculation.Commission);
        public string Benefits => Num(Model.Calculation.Benefits);
    }
}
