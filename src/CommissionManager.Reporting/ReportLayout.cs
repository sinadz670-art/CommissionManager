using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Engine;

namespace CommissionManager.Reporting;

public enum CellFormat { Text, Integer, Amount, Percentage }
#if INTERNATIONAL_EDITION
public sealed record ReportCell(string Text, decimal? Value = null, CellFormat Format = CellFormat.Text, bool Achieved = false, CurrencyDefinition? Currency = null)
#else
public sealed record ReportCell(string Text, decimal? Value = null, CellFormat Format = CellFormat.Text, bool Achieved = false)
#endif
{
#if INTERNATIONAL_EDITION
    public string Display => Value is decimal amount ? (Currency is { } currency ? currency.Code + " " + amount.ToString($"N{currency.Decimals}", System.Globalization.CultureInfo.InvariantCulture)
        : EditionDates.Number(amount) + (Format == CellFormat.Percentage ? "%" : "")) : Text;
#else
    public string Display => Value is decimal amount ? EditionDates.Number(amount) + (Format == CellFormat.Percentage ? "٪" : "") : Text;
#endif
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
#if INTERNATIONAL_EDITION
        string currency = report.Period.Currency.Code;
        ReportCell A(decimal? amount) => Amount(report.Period.Currency, amount);
#else
        string currency = report.Policy.CurrencyLabel;
#endif
        if (report.Components is { } components) return DynamicSeller(report, components);
        var levels = result.Bands;
        var rules = report.Rules.Commission.ToDictionary(x => x.Name, StringComparer.Ordinal);
        return
        [
            new(EditionText.Get("SellerAndPeriodDetails"), [
                [T(EditionText.Get("SellerName")), T(seller.Name), T(EditionText.Get("DisplayNameOrAlias")), T(seller.Alias)],
                [T(EditionText.Get("SellerCode")), T(seller.Code), T(EditionText.Get("CommissionMethod_4819a29c")), T(seller.Method)],
                [T(EditionText.Get("CustomerCount")), I(seller.Customers), T(EditionText.Get("PeriodCustomers")), I(seller.Input.Customers)],
                [T(EditionText.Get("FinalInvoices")), I(seller.Input.Invoices), T(EditionText.Get("MethodVersion")), I(seller.MethodVersion)],
                [T(EditionText.Get("Campaign_303d5d91")), T(p.Campaign), T(EditionText.Get("PeriodRevision")), I(p.Revision)],
                [T(EditionText.Get("StartDate")), T(EditionDates.Date(p.Start)), T(EditionText.Get("EndDate")), T(EditionDates.Date(p.End))],
                [T(EditionText.Get("Status")), T(p.Status == PeriodStatus.Finalized ? EditionText.Get("Finalized") : EditionText.Get("Draft")), T(EditionText.Get("EngineVersion_192722e6")), T(report.EngineVersion)],
                [T(EditionText.Get("StandardSalesTarget")), A(standard.SalesTarget), T(EditionText.Get("StandardCommissionRate")), P(standard.Rate)],
                [T(EditionText.Get("StandardRetailRecruitmentReward")), A(standard.RetailReward), T(EditionText.Get("StandardWholesaleRecruitmentReward")), A(standard.WholesaleReward)]
            ]),
            new($"{EditionText.Get("SalesCommission_3b051448")}{currency})", [
                BandRow(EditionText.Get("TierName"), levels, b => T(b.Name)),
                BandRow(EditionText.Get("SalesTargetMultiplier_fee106f8"), levels, b => P(rules[b.Name].SalesMultiplier)),
                BandRow(EditionText.Get("CommissionMultiplier_e0c92118"), levels, b => P(rules[b.Name].CommissionMultiplier)),
#if INTERNATIONAL_EDITION
                BandRow("Minimum amount (inclusive)", levels, b => A(decimal.Ceiling(b.Minimum))),
#else
                BandRow("حداقل مبلغ (شامل)", levels, b => A(b.Minimum)),
#endif
                BandRow(EditionText.Get("MaximumAmountInclusive"), levels, b => b.UpperExclusive is decimal max ? A(decimal.Ceiling(max) - 1) : T(EditionText.Get("NoUpperLimit"))),
                BandRow(EditionText.Get("TierCommissionRate"), levels, b => P(b.Rate)),
                BandRow(EditionText.Get("PeriodSales"), levels, b => b.Achieved ? A(seller.Input.Sales) : T("")),
                BandRow(EditionText.Get("CommissionAmount"), levels, b => b.Achieved ? A(result.Commission) : T(""))
            ], true),
#if INTERNATIONAL_EDITION
            Rewards($"Retail Recruitment Reward ({currency})", result.Retail, report.Period.Currency),
            Rewards($"Wholesale Recruitment Reward ({currency})", result.Wholesale, report.Period.Currency),
#else
            Rewards($"پاداش جذب و فعال‌سازی خرده‌فروش ({currency})", result.Retail),
            Rewards($"پاداش جذب و فعال‌سازی عمده‌فروش ({currency})", result.Wholesale),
#endif
            new($"{EditionText.Get("TotalBenefits_d1af6a81")}{currency})", [
                [T(EditionText.Get("SalesAmount")), A(seller.Input.Sales)],
                [T(EditionText.Get("SalesTierReached")), T(result.Level ?? EditionText.Get("BelowMinimumTier"))],
                [T(EditionText.Get("EffectiveCommissionRate")), P(result.EffectiveRate)],
                [T(EditionText.Get("CommissionEarned")), A(result.Commission)],
                [T(EditionText.Get("RetailRecruitmentReward_af493236")), A(result.Retail.Amount)],
                [T(EditionText.Get("WholesaleRecruitmentReward_26f251d0")), A(result.Wholesale.Amount)],
                [T(EditionText.Get("TotalSellerBenefits")), A(result.Benefits)]
            ])
        ];
    }

    public static ReportSection Supervisor(PeriodReport report)
    {
#if INTERNATIONAL_EDITION
        ReportCell A(decimal? value) => Amount(report.Period.Currency, value);
#endif
        bool shares = report.Sellers.Any(s => s.Components?.Any(c => c.Assignment.SupervisorPercent.HasValue) == true);
        var rows = new List<IReadOnlyList<ReportCell>>
        {
            new[] { T(EditionText.Get("SellerName")), T(EditionText.Get("SellerCode")), T(EditionText.Get(shares ? "ComponentHeading" : "SalesCommissionComponent")), T(EditionText.Get("TierReached")), T(EditionText.Get("SellerCommissionRate")),
                T(EditionText.Get(shares ? "RateBasis" : "SupervisorMultiplier_6f4479b3")), T(EditionText.Get(shares ? "ComponentSupervisorRate" : "EffectiveSupervisorRate")), T(EditionText.Get(shares ? "ShareBase" : "PeriodSales_4f204975")), T(EditionText.Get("SupervisorCommission_2ba169fb")) }
        };
        foreach (var seller in report.Sellers)
        {
            if (seller.Components is { } components)
            {
                foreach (var component in components)
                {
                    if (shares && (component.Assignment.SupervisorPercent.HasValue || component.Type != ComponentType.PeriodCommission))
                    {
                        rows.Add([T(seller.Seller.Name), T(seller.Seller.Code), T(component.Name),
                            T(component.AchievedLevel ?? EditionText.Get("BelowMinimumTier")),
                            component.EffectiveRate is decimal rate ? P(rate) : T("—"), T(EditionText.Get("PayoutBase")),
                            P(component.SupervisorRate ?? 0), A(component.Amount), A(component.SupervisorAmount ?? 0)]);
                    }
                    else if (component.Type == ComponentType.PeriodCommission)
                        Add(component.Name, component.AchievedLevel, component.EffectiveRate, component.CommissionBands?.SingleOrDefault(x => x.Achieved),
                            component.SupervisorRate, component.Assignment.Actual.Sales, component.SupervisorAmount);
                }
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
            rows.Add(Total($"{EditionText.Get("TotalFor")}{seller.Seller.Name} · {seller.Seller.Code}", seller.Calculation.Supervisor));

            void Add(string name, string? level, decimal? rate, CommissionBand? achieved, decimal? supervisorRate, long sales, decimal? amount) =>
                rows.Add([T(seller.Seller.Name), T(seller.Seller.Code), T(name), T(level ?? EditionText.Get("BelowMinimumTier")), P(rate),
                    shares ? T(EditionText.Get("LegacyTierRate")) : achieved is null ? T("—") : P(achieved.SupervisorMultiplier), P(supervisorRate), A(sales), A(amount)]);
        }
        rows.Add(Total(EditionText.Get("TotalSupervisorCommission"), report.Supervisor));
#if INTERNATIONAL_EDITION
        return new ReportSection($"Supervisor commission ({report.Period.Currency.Code})", rows, true);
#else
        return new ReportSection("پورسانت مسئول فروش (ریال)", rows, true);
#endif

#if INTERNATIONAL_EDITION
        ReportCell[] Total(string name, decimal? value) => [T(name), T(""), T(""), T(""), T(""), T(""), T(""), T(""), A(value)];
#else
        static ReportCell[] Total(string name, decimal? value) => [T(name), T(""), T(""), T(""), T(""), T(""), T(""), T(""), A(value)];
#endif
    }

    private static IReadOnlyList<ReportSection> DynamicSeller(SellerReport report, IReadOnlyList<ComponentResult> components)
    {
        var seller = report.Seller;
        var period = report.Period;
#if INTERNATIONAL_EDITION
        string currency = report.Period.Currency.Code;
        ReportCell A(decimal? amount) => Amount(report.Period.Currency, amount);
#else
        string currency = report.Policy.CurrencyLabel;
#endif
        var sections = new List<ReportSection>
        {
            new(EditionText.Get("SellerAndPeriodDetails"), [
                [T(EditionText.Get("SellerName")), T(seller.Name), T(EditionText.Get("DisplayNameOrAlias")), T(seller.Alias)],
                [T(EditionText.Get("SellerCode")), T(seller.Code), T(EditionText.Get("CommissionMethod")), T(seller.Method)],
                [T(EditionText.Get("CustomerCount")), I(seller.Customers), T(EditionText.Get("PeriodCustomers")), I(seller.Input.Customers)],
                [T(EditionText.Get("FinalInvoices")), I(seller.Input.Invoices), T(EditionText.Get("MethodVersion")), I(seller.MethodVersion)],
                [T(EditionText.Get("Campaign_303d5d91")), T(period.Campaign), T(EditionText.Get("PeriodRevision")), I(period.Revision)],
                [T(EditionText.Get("StartDate")), T(EditionDates.Date(period.Start)), T(EditionText.Get("EndDate")), T(EditionDates.Date(period.End))],
                [T(EditionText.Get("Status")), T(period.Status == PeriodStatus.Finalized ? EditionText.Get("Finalized") : EditionText.Get("Draft")), T(EditionText.Get("EngineVersion_192722e6")), T(report.EngineVersion)]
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
                        BandRow(EditionText.Get("TierName"), bands, x => T(x.Name)),
                        BandRow(EditionText.Get("SalesTargetMultiplier_fee106f8"), bands, x => P(rules[x.Name].SalesMultiplier)),
                        BandRow(EditionText.Get("CommissionMultiplier_e0c92118"), bands, x => P(rules[x.Name].CommissionMultiplier)),
#if INTERNATIONAL_EDITION
                        BandRow("Minimum amount (inclusive)", bands, x => A(decimal.Ceiling(x.Minimum))),
#else
                        BandRow("حداقل مبلغ (شامل)", bands, x => A(x.Minimum)),
#endif
                        BandRow(EditionText.Get("MaximumAmountInclusive"), bands, x => x.UpperExclusive is decimal max ? A(decimal.Ceiling(max) - 1) : T(EditionText.Get("NoUpperLimit"))),
                        BandRow(EditionText.Get("TierCommissionRate"), bands, x => P(x.Rate)),
                        [T(EditionText.Get("StandardSalesTarget_4b1e183b")), A(assigned.Standard?.SalesTarget), T(EditionText.Get("StandardRate")), P(assigned.Standard?.Rate)],
                        [T(EditionText.Get("PeriodSales")), A(assigned.Actual.Sales), T(EditionText.Get("TierReached")), T(component.AchievedLevel ?? EditionText.Get("BelowMinimumTier"))],
                        [T(EditionText.Get("CommissionAmount")), A(component.Amount), T(EditionText.Get("EffectiveRate")), P(component.EffectiveRate)]
                    ], true));
                    break;
                case ComponentType.ProductSales when !assigned.Rule.UsesRewardRate:
                    var products = component.ProductBands!;
                    sections.Add(new(title, [
                        ProductRow(EditionText.Get("TierName"), x => T(x.Name)),
                        ProductRow(EditionText.Get("MinimumUnitsSold_8d689b94"), x => I(x.Minimum)),
                        ProductRow(EditionText.Get("MaximumUnitsSoldInclusive"), x => x.MaximumInclusive is int maximum ? I(maximum) : T(EditionText.Get("NoUpperLimit"))),
                        ProductRow(EditionText.Get("TierReward_25afd64e"), x => A(x.Reward)),
                        [T(EditionText.Get("UnitsSold")), I(assigned.Actual.Quantity), T(EditionText.Get("TierReached")), T(component.AchievedLevel ?? EditionText.Get("BelowMinimumTier"))],
                        [T(EditionText.Get("RewardEarned")), A(component.Amount)]
                    ], true));
                    ReportCell[] ProductRow(string label, Func<ProductBand, ReportCell> selector) =>
                        products.Select(x => selector(x) with { Achieved = x.Achieved }).Prepend(T(label)).ToArray();
                    break;
                default:
#if INTERNATIONAL_EDITION
                    var section = Rewards(title, component.Recruitment!, report.Period.Currency, assigned.Rule.UsesRewardRate);
#else
                    var section = Rewards(title, component.Recruitment!, assigned.Rule.UsesRewardRate);
#endif
                    var rows = section.Rows.Append([T(EditionText.Get(assigned.Rule.UsesRewardRate ? "StandardProductRewardAmount" : "StandardReward")), A(assigned.Standard?.Reward)]);
                    if (assigned.Rule.UsesRewardRate)
                    {
                        var appliedRate = component.Recruitment!.Levels.SingleOrDefault(x => x.Achieved)?.Multiplier;
                        rows = rows.Append([T(EditionText.Get("ApplicableProductRate")), appliedRate is decimal coefficient ? P(coefficient) : T("—")]);
                    }
                    sections.Add(section with { Rows = rows.ToArray() });
                    break;
            }
        }
        var summary = components.Select<ComponentResult, IReadOnlyList<ReportCell>>(x => [T(x.Name), A(x.Amount)]).ToList();
        summary.Add([T(EditionText.Get("TotalSellerBenefits")), A(report.Calculation.Benefits)]);
        sections.Add(new($"{EditionText.Get("TotalBenefits_d1af6a81")}{currency})", summary));
        return sections;
    }

#if INTERNATIONAL_EDITION
    private static ReportSection Rewards(string title, RewardBreakdown reward, CurrencyDefinition currency, bool product = false)
    {
        ReportCell A(decimal? amount) => Amount(currency, amount);
        return new(title, [
#else
    private static ReportSection Rewards(string title, RewardBreakdown reward, bool product = false) => new(title, [
#endif
        RewardRow(EditionText.Get("TierName"), reward.Levels, x => T(x.Name)),
        RewardRow(EditionText.Get(product ? "MinimumUnitsSold" : "MinimumCount"), reward.Levels, x => I(x.Minimum)),
        RewardRow(EditionText.Get(product ? "ProductRewardRate" : "RewardMultiplier_695ee5d7"), reward.Levels, x => P(x.Multiplier)),
        RewardRow(EditionText.Get("TierReward_3cdf43a8"), reward.Levels, x => A(x.Amount)),
        [T(EditionText.Get(product ? "UnitsSold" : "ActualCount")), I(reward.Count), T(EditionText.Get("TierReached")), T(reward.Levels.SingleOrDefault(x => x.Achieved)?.Name ?? EditionText.Get("BelowMinimumTier"))],
        [T(EditionText.Get("FinalReward")), A(reward.Amount)]
#if INTERNATIONAL_EDITION
        ], true);
    }
#else
    ], true);
#endif

    private static ReportCell[] BandRow(string label, IReadOnlyList<CommissionBand> levels, Func<CommissionBand, ReportCell> selector) =>
        levels.Select(x => selector(x) with { Achieved = x.Achieved }).Prepend(T(label)).ToArray();
    private static ReportCell[] RewardRow(string label, IReadOnlyList<RewardBand> levels, Func<RewardBand, ReportCell> selector) =>
        levels.Select(x => selector(x) with { Achieved = x.Achieved }).Prepend(T(label)).ToArray();

    public static ReportCell T(string text) => new(text);
    public static ReportCell I(decimal value) => new("", value, CellFormat.Integer);
#if INTERNATIONAL_EDITION
    private static ReportCell Amount(CurrencyDefinition currency, decimal? minor) =>
        new("Pending approval", minor is decimal value ? currency.Major(value) : null, CellFormat.Amount, Currency: currency);
#else
    public static ReportCell A(decimal? value) => new("در انتظار تأیید", value, CellFormat.Amount);
#endif
    public static ReportCell P(decimal? value) => new(EditionText.Get("PendingApproval"), value, CellFormat.Percentage);
}
