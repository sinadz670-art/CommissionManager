using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Engine;

namespace CommissionManager.Reporting;

public enum CellFormat { Text, Integer, Amount, Percentage }
public sealed record ReportCell(string Text, decimal? Value = null, CellFormat Format = CellFormat.Text, bool Achieved = false)
{
    public string Display => Value is decimal amount ? PersianDates.Number(amount) + (Format == CellFormat.Percentage ? "٪" : "") : Text;
}
public sealed record ReportSection(string Title, IReadOnlyList<IReadOnlyList<ReportCell>> Rows, bool HasHeaders = false);

public static class ReportLayout
{
    public static IReadOnlyList<ReportSection> Seller(SellerReport report)
    {
        var p = report.Period;
        var seller = report.Seller;
        var result = report.Calculation;
        var standard = seller.Standard;
        string currency = report.Policy.CurrencyLabel;
        if (report.Components is { } components) return DynamicSeller(report, components);
        var levels = result.Bands;
        var rules = report.Rules.Commission.ToDictionary(x => x.Name, StringComparer.Ordinal);
        return
        [
            new("اطلاعات فروشنده و دوره", [
                [T("نام فروشنده"), T(seller.Name), T("نام شغلی"), T(seller.Alias)],
                [T("کد فروشنده"), T(seller.Code), T("نوع پورسانت"), T(seller.Method)],
                [T("تعداد مشتریان"), I(seller.Customers), T("مشتریان دوره"), I(seller.Input.Customers)],
                [T("فاکتور نهایی"), I(seller.Input.Invoices), T("نسخه روش"), I(seller.MethodVersion)],
                [T("طرح فروش"), T(p.Campaign), T("نسخه دوره"), I(p.Revision)],
                [T("تاریخ شروع"), T(PersianDates.Date(p.Start)), T("تاریخ پایان"), T(PersianDates.Date(p.End))],
                [T("وضعیت"), T(p.Status == PeriodStatus.Finalized ? "نهایی" : "پیش‌نویس"), T("نسخه موتور"), T(report.EngineVersion)],
                [T("مبلغ استاندارد فروش"), A(standard.SalesTarget), T("درصد پورسانت استاندارد"), P(standard.Rate)],
                [T("پاداش استاندارد خرده‌فروش"), A(standard.RetailReward), T("پاداش استاندارد عمده‌فروش"), A(standard.WholesaleReward)]
            ]),
            new($"پورسانت دوره ({currency})", [
                BandRow("نام سطح", levels, b => T(b.Name)),
                BandRow("ضریب مبلغ سطح", levels, b => P(rules[b.Name].SalesMultiplier)),
                BandRow("ضریب پورسانت سطح", levels, b => P(rules[b.Name].CommissionMultiplier)),
                BandRow("حداقل مبلغ (شامل)", levels, b => A(b.Minimum)),
                BandRow("سقف مبلغ (شامل)", levels, b => b.UpperExclusive is decimal max ? A(decimal.Ceiling(max) - 1) : T("بدون سقف")),
                BandRow("درصد پورسانت سطح", levels, b => P(b.Rate)),
                BandRow("مبلغ فروش دوره", levels, b => b.Achieved ? A(seller.Input.Sales) : T("")),
                BandRow("مبلغ پورسانت", levels, b => b.Achieved ? A(result.Commission) : T(""))
            ], true),
            Rewards($"پاداش جذب و فعال‌سازی خرده‌فروش ({currency})", result.Retail),
            Rewards($"پاداش جذب و فعال‌سازی عمده‌فروش ({currency})", result.Wholesale),
            new($"جمع مزایا ({currency})", [
                [T("مبلغ فروش"), A(seller.Input.Sales)],
                [T("سطح فروش کسب‌شده"), T(result.Level ?? "زیر حداقل سطح")],
                [T("درصد پورسانت محاسبه‌شده"), P(result.EffectiveRate)],
                [T("مبلغ پورسانت کسب‌شده"), A(result.Commission)],
                [T("پاداش خرده‌فروش"), A(result.Retail.Amount)],
                [T("پاداش عمده‌فروش"), A(result.Wholesale.Amount)],
                [T("جمع مزایای فروشنده"), A(result.Benefits)]
            ])
        ];
    }

    public static ReportSection Supervisor(PeriodReport report)
    {
        var rows = new List<IReadOnlyList<ReportCell>>
        {
            new[] { T("نام فروشنده"), T("کد فروشنده"), T("مؤلفه پورسانت دوره"), T("سطح کسب‌شده"), T("درصد پورسانت فروشنده"),
                T("ضریب مسئول فروش"), T("درصد نهایی مسئول فروش"), T("مبلغ فروش دوره (ریال)"), T("پورسانت مسئول فروش (ریال)") }
        };
        foreach (var seller in report.Sellers)
        {
            if (seller.Components is { } components)
            {
                foreach (var component in components.Where(x => x.Type == ComponentType.PeriodCommission))
                    Add(component.Name, component.AchievedLevel, component.EffectiveRate, component.CommissionBands?.SingleOrDefault(x => x.Achieved),
                        component.SupervisorRate, component.Assignment.Actual.Sales, component.SupervisorAmount);
            }
            else
            {
                var result = seller.Calculation;
                var achieved = result.Bands.SingleOrDefault(x => x.Achieved);
                decimal? supervisorRate = seller.Policy.SupervisorRuleId == StandardRateSupervisorRule.Version
                    ? StandardRateSupervisorRule.EffectiveRate(seller.Seller.Standard.Rate, achieved) : null;
                Add(MethodComponent.Label(ComponentType.PeriodCommission), result.Level, result.EffectiveRate,
                    achieved, supervisorRate, seller.Seller.Input.Sales, result.Supervisor);
            }
            rows.Add(Total($"جمع {seller.Seller.Name} · {seller.Seller.Code}", seller.Calculation.Supervisor));

            void Add(string name, string? level, decimal? rate, CommissionBand? achieved, decimal? supervisorRate, long sales, decimal? amount) =>
                rows.Add([T(seller.Seller.Name), T(seller.Seller.Code), T(name), T(level ?? "زیر حداقل سطح"), P(rate),
                    achieved is null ? T("—") : P(achieved.SupervisorMultiplier), P(supervisorRate), A(sales), A(amount)]);
        }
        rows.Add(Total("جمع پورسانت مسئول فروش", report.Supervisor));
        return new ReportSection("پورسانت مسئول فروش (ریال)", rows, true);

        static ReportCell[] Total(string name, decimal? value) => [T(name), T(""), T(""), T(""), T(""), T(""), T(""), T(""), A(value)];
    }

    private static IReadOnlyList<ReportSection> DynamicSeller(SellerReport report, IReadOnlyList<ComponentResult> components)
    {
        var seller = report.Seller;
        var period = report.Period;
        string currency = report.Policy.CurrencyLabel;
        var sections = new List<ReportSection>
        {
            new("اطلاعات فروشنده و دوره", [
                [T("نام فروشنده"), T(seller.Name), T("نام شغلی"), T(seller.Alias)],
                [T("کد فروشنده"), T(seller.Code), T("روش پورسانت"), T(seller.Method)],
                [T("تعداد مشتریان"), I(seller.Customers), T("مشتریان دوره"), I(seller.Input.Customers)],
                [T("فاکتور نهایی"), I(seller.Input.Invoices), T("نسخه روش"), I(seller.MethodVersion)],
                [T("طرح فروش"), T(period.Campaign), T("نسخه دوره"), I(period.Revision)],
                [T("تاریخ شروع"), T(PersianDates.Date(period.Start)), T("تاریخ پایان"), T(PersianDates.Date(period.End))],
                [T("وضعیت"), T(period.Status == PeriodStatus.Finalized ? "نهایی" : "پیش‌نویس"), T("نسخه موتور"), T(report.EngineVersion)]
            ])
        };
        foreach (var component in components)
        {
            var assigned = component.Assignment;
            string title = $"{component.Name} ({currency})";
            switch (component.Type)
            {
                case ComponentType.PeriodCommission:
                    var bands = component.CommissionBands!;
                    var rules = assigned.Rule.Commission.ToDictionary(x => x.Name, StringComparer.Ordinal);
                    sections.Add(new(title, [
                        BandRow("نام سطح", bands, x => T(x.Name)),
                        BandRow("ضریب مبلغ سطح", bands, x => P(rules[x.Name].SalesMultiplier)),
                        BandRow("ضریب پورسانت سطح", bands, x => P(rules[x.Name].CommissionMultiplier)),
                        BandRow("حداقل مبلغ (شامل)", bands, x => A(x.Minimum)),
                        BandRow("سقف مبلغ (شامل)", bands, x => x.UpperExclusive is decimal max ? A(decimal.Ceiling(max) - 1) : T("بدون سقف")),
                        BandRow("درصد پورسانت سطح", bands, x => P(x.Rate)),
                        [T("فروش استاندارد"), A(assigned.Standard?.SalesTarget), T("درصد استاندارد"), P(assigned.Standard?.Rate)],
                        [T("مبلغ فروش دوره"), A(assigned.Actual.Sales), T("سطح کسب‌شده"), T(component.AchievedLevel ?? "زیر حداقل سطح")],
                        [T("مبلغ پورسانت"), A(component.Amount), T("درصد محاسبه‌شده"), P(component.EffectiveRate)]
                    ], true));
                    break;
                case ComponentType.ProductSales:
                    var products = component.ProductBands!;
                    sections.Add(new(title, [
                        ProductRow("نام سطح", x => T(x.Name)),
                        ProductRow("حداقل تعداد فروش", x => I(x.Minimum)),
                        ProductRow("حداکثر تعداد فروش (شامل)", x => x.MaximumInclusive is int maximum ? I(maximum) : T("بدون سقف")),
                        ProductRow("مبلغ پاداش هر سطح", x => A(x.Reward)),
                        [T("تعداد کالای فروخته‌شده"), I(assigned.Actual.Quantity), T("سطح کسب‌شده"), T(component.AchievedLevel ?? "زیر حداقل سطح")],
                        [T("مبلغ پاداش کسب‌شده"), A(component.Amount)]
                    ], true));
                    ReportCell[] ProductRow(string label, Func<ProductBand, ReportCell> selector) =>
                        products.Select(x => selector(x) with { Achieved = x.Achieved }).Prepend(T(label)).ToArray();
                    break;
                default:
                    var section = Rewards(title, component.Recruitment!);
                    sections.Add(section with { Rows = [.. section.Rows, [T("پاداش استاندارد"), A(assigned.Standard?.Reward)]] });
                    break;
            }
        }
        var summary = components.Select<ComponentResult, IReadOnlyList<ReportCell>>(x => [T(x.Name), A(x.Amount)]).ToList();
        summary.Add([T("جمع مزایای فروشنده"), A(report.Calculation.Benefits)]);
        sections.Add(new($"جمع مزایا ({currency})", summary));
        return sections;
    }

    private static ReportSection Rewards(string title, RewardBreakdown reward) => new(title, [
        RewardRow("نام سطح", reward.Levels, x => T(x.Name)),
        RewardRow("حداقل تعداد", reward.Levels, x => I(x.Minimum)),
        RewardRow("ضریب پاداش", reward.Levels, x => P(x.Multiplier)),
        RewardRow("مبلغ پاداش سطح", reward.Levels, x => A(x.Amount)),
        [T("تعداد واقعی"), I(reward.Count), T("سطح کسب‌شده"), T(reward.Levels.SingleOrDefault(x => x.Achieved)?.Name ?? "زیر حداقل سطح")],
        [T("پاداش نهایی"), A(reward.Amount)]
    ], true);

    private static ReportCell[] BandRow(string label, IReadOnlyList<CommissionBand> levels, Func<CommissionBand, ReportCell> selector) =>
        levels.Select(x => selector(x) with { Achieved = x.Achieved }).Prepend(T(label)).ToArray();
    private static ReportCell[] RewardRow(string label, IReadOnlyList<RewardBand> levels, Func<RewardBand, ReportCell> selector) =>
        levels.Select(x => selector(x) with { Achieved = x.Achieved }).Prepend(T(label)).ToArray();

    public static ReportCell T(string text) => new(text);
    public static ReportCell I(decimal value) => new("", value, CellFormat.Integer);
    public static ReportCell A(decimal? value) => new("در انتظار تأیید", value, CellFormat.Amount);
    public static ReportCell P(decimal? value) => new("در انتظار تأیید", value, CellFormat.Percentage);
}
