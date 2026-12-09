using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Engine;

namespace CommissionManager.Reporting;

public enum CellFormat { Text, Integer, Amount, Percentage }
public sealed record ReportCell(string Text, decimal? Value = null, CellFormat Format = CellFormat.Text, bool Achieved = false, CurrencyDefinition? Currency = null)
{
    public string Display => Value is decimal amount ? (Currency is { } currency ? currency.Code + " " + amount.ToString($"N{currency.Decimals}", System.Globalization.CultureInfo.InvariantCulture)
        : EnglishDates.Number(amount) + (Format == CellFormat.Percentage ? "%" : "")) : Text;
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
        string currency = report.Period.Currency.Code;
        ReportCell A(decimal? amount) => Amount(report.Period.Currency, amount);
        if (report.Components is { } components) return DynamicSeller(report, components);
        var levels = result.Bands;
        var rules = report.Rules.Commission.ToDictionary(x => x.Name, StringComparer.Ordinal);
        return
        [
            new("Seller and period details", [
                [T("Seller name"), T(seller.Name), T("Display name or alias"), T(seller.Alias)],
                [T("Seller code"), T(seller.Code), T("Commission method"), T(seller.Method)],
                [T("Customer count"), I(seller.Customers), T("Period customers"), I(seller.Input.Customers)],
                [T("Final invoices"), I(seller.Input.Invoices), T("Method version"), I(seller.MethodVersion)],
                [T("Campaign"), T(p.Campaign), T("Period revision"), I(p.Revision)],
                [T("Start date"), T(EnglishDates.Date(p.Start)), T("End date"), T(EnglishDates.Date(p.End))],
                [T("Status"), T(p.Status == PeriodStatus.Finalized ? "Finalized" : "Draft"), T("Engine version"), T(report.EngineVersion)],
                [T("Standard sales target"), A(standard.SalesTarget), T("Standard commission rate (%)"), P(standard.Rate)],
                [T("Standard retail recruitment reward"), A(standard.RetailReward), T("Standard wholesale recruitment reward"), A(standard.WholesaleReward)]
            ]),
            new($"Sales Commission ({currency})", [
                BandRow("Tier name", levels, b => T(b.Name)),
                BandRow("Sales target multiplier", levels, b => P(rules[b.Name].SalesMultiplier)),
                BandRow("Commission multiplier", levels, b => P(rules[b.Name].CommissionMultiplier)),
                BandRow("Minimum amount (inclusive)", levels, b => A(decimal.Ceiling(b.Minimum))),
                BandRow("Maximum amount (inclusive)", levels, b => b.UpperExclusive is decimal max ? A(decimal.Ceiling(max) - 1) : T("No upper limit")),
                BandRow("Tier commission rate", levels, b => P(b.Rate)),
                BandRow("Period sales", levels, b => b.Achieved ? A(seller.Input.Sales) : T("")),
                BandRow("Commission amount", levels, b => b.Achieved ? A(result.Commission) : T(""))
            ], true),
            Rewards($"Retail Recruitment Reward ({currency})", result.Retail, report.Period.Currency),
            Rewards($"Wholesale Recruitment Reward ({currency})", result.Wholesale, report.Period.Currency),
            new($"Total Benefits ({currency})", [
                [T("Sales amount"), A(seller.Input.Sales)],
                [T("Sales tier reached"), T(result.Level ?? "Below minimum tier")],
                [T("Effective commission rate"), P(result.EffectiveRate)],
                [T("Commission earned"), A(result.Commission)],
                [T("Retail recruitment reward"), A(result.Retail.Amount)],
                [T("Wholesale recruitment reward"), A(result.Wholesale.Amount)],
                [T("Total seller benefits"), A(result.Benefits)]
            ])
        ];
    }

    public static ReportSection Supervisor(PeriodReport report)
    {
        ReportCell A(decimal? value) => Amount(report.Period.Currency, value);
        var rows = new List<IReadOnlyList<ReportCell>>
        {
            new[] { T("Seller name"), T("Seller code"), T("Sales Commission component"), T("Tier reached"), T("Seller commission rate"),
                T("Supervisor multiplier"), T("Effective supervisor rate"), T("Period sales"), T("Supervisor commission") }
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
            rows.Add(Total($"Total for {seller.Seller.Name} · {seller.Seller.Code}", seller.Calculation.Supervisor));

            void Add(string name, string? level, decimal? rate, CommissionBand? achieved, decimal? supervisorRate, long sales, decimal? amount) =>
                rows.Add([T(seller.Seller.Name), T(seller.Seller.Code), T(name), T(level ?? "Below minimum tier"), P(rate),
                    achieved is null ? T("—") : P(achieved.SupervisorMultiplier), P(supervisorRate), A(sales), A(amount)]);
        }
        rows.Add(Total("Total supervisor commission", report.Supervisor));
        return new ReportSection($"Supervisor commission ({report.Period.Currency.Code})", rows, true);

        ReportCell[] Total(string name, decimal? value) => [T(name), T(""), T(""), T(""), T(""), T(""), T(""), T(""), A(value)];
    }

    private static IReadOnlyList<ReportSection> DynamicSeller(SellerReport report, IReadOnlyList<ComponentResult> components)
    {
        var seller = report.Seller;
        var period = report.Period;
        string currency = report.Period.Currency.Code;
        ReportCell A(decimal? amount) => Amount(report.Period.Currency, amount);
        var sections = new List<ReportSection>
        {
            new("Seller and period details", [
                [T("Seller name"), T(seller.Name), T("Display name or alias"), T(seller.Alias)],
                [T("Seller code"), T(seller.Code), T("Commission method"), T(seller.Method)],
                [T("Customer count"), I(seller.Customers), T("Period customers"), I(seller.Input.Customers)],
                [T("Final invoices"), I(seller.Input.Invoices), T("Method version"), I(seller.MethodVersion)],
                [T("Campaign"), T(period.Campaign), T("Period revision"), I(period.Revision)],
                [T("Start date"), T(EnglishDates.Date(period.Start)), T("End date"), T(EnglishDates.Date(period.End))],
                [T("Status"), T(period.Status == PeriodStatus.Finalized ? "Finalized" : "Draft"), T("Engine version"), T(report.EngineVersion)]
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
                        BandRow("Tier name", bands, x => T(x.Name)),
                        BandRow("Sales target multiplier", bands, x => P(rules[x.Name].SalesMultiplier)),
                        BandRow("Commission multiplier", bands, x => P(rules[x.Name].CommissionMultiplier)),
                        BandRow("Minimum amount (inclusive)", bands, x => A(decimal.Ceiling(x.Minimum))),
                        BandRow("Maximum amount (inclusive)", bands, x => x.UpperExclusive is decimal max ? A(decimal.Ceiling(max) - 1) : T("No upper limit")),
                        BandRow("Tier commission rate", bands, x => P(x.Rate)),
                        [T("Standard sales target"), A(assigned.Standard?.SalesTarget), T("Standard rate"), P(assigned.Standard?.Rate)],
                        [T("Period sales"), A(assigned.Actual.Sales), T("Tier reached"), T(component.AchievedLevel ?? "Below minimum tier")],
                        [T("Commission amount"), A(component.Amount), T("Effective rate"), P(component.EffectiveRate)]
                    ], true));
                    break;
                case ComponentType.ProductSales:
                    var products = component.ProductBands!;
                    sections.Add(new(title, [
                        ProductRow("Tier name", x => T(x.Name)),
                        ProductRow("Minimum units sold", x => I(x.Minimum)),
                        ProductRow("Maximum units sold (inclusive)", x => x.MaximumInclusive is int maximum ? I(maximum) : T("No upper limit")),
                        ProductRow("Tier reward", x => A(x.Reward)),
                        [T("Units sold"), I(assigned.Actual.Quantity), T("Tier reached"), T(component.AchievedLevel ?? "Below minimum tier")],
                        [T("Reward earned"), A(component.Amount)]
                    ], true));
                    ReportCell[] ProductRow(string label, Func<ProductBand, ReportCell> selector) =>
                        products.Select(x => selector(x) with { Achieved = x.Achieved }).Prepend(T(label)).ToArray();
                    break;
                default:
                    var section = Rewards(title, component.Recruitment!, report.Period.Currency);
                    sections.Add(section with { Rows = [.. section.Rows, [T("Standard reward"), A(assigned.Standard?.Reward)]] });
                    break;
            }
        }
        var summary = components.Select<ComponentResult, IReadOnlyList<ReportCell>>(x => [T(x.Name), A(x.Amount)]).ToList();
        summary.Add([T("Total seller benefits"), A(report.Calculation.Benefits)]);
        sections.Add(new($"Total Benefits ({currency})", summary));
        return sections;
    }

    private static ReportSection Rewards(string title, RewardBreakdown reward, CurrencyDefinition currency)
    {
        ReportCell A(decimal? amount) => Amount(currency, amount);
        return new(title, [
        RewardRow("Tier name", reward.Levels, x => T(x.Name)),
        RewardRow("Minimum count", reward.Levels, x => I(x.Minimum)),
        RewardRow("Reward multiplier", reward.Levels, x => P(x.Multiplier)),
        RewardRow("Tier reward", reward.Levels, x => A(x.Amount)),
        [T("Actual count"), I(reward.Count), T("Tier reached"), T(reward.Levels.SingleOrDefault(x => x.Achieved)?.Name ?? "Below minimum tier")],
        [T("Final reward"), A(reward.Amount)]
        ], true);
    }

    private static ReportCell[] BandRow(string label, IReadOnlyList<CommissionBand> levels, Func<CommissionBand, ReportCell> selector) =>
        levels.Select(x => selector(x) with { Achieved = x.Achieved }).Prepend(T(label)).ToArray();
    private static ReportCell[] RewardRow(string label, IReadOnlyList<RewardBand> levels, Func<RewardBand, ReportCell> selector) =>
        levels.Select(x => selector(x) with { Achieved = x.Achieved }).Prepend(T(label)).ToArray();

    public static ReportCell T(string text) => new(text);
    public static ReportCell I(decimal value) => new("", value, CellFormat.Integer);
    private static ReportCell Amount(CurrencyDefinition currency, decimal? minor) =>
        new("Pending approval", minor is decimal value ? currency.Major(value) : null, CellFormat.Amount, Currency: currency);
    public static ReportCell P(decimal? value) => new("Pending approval", value, CellFormat.Percentage);
}
