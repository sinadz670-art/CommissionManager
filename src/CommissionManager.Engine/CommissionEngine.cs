using CommissionManager.Domain;

namespace CommissionManager.Engine;

public sealed record CommissionBand(string Name, decimal Minimum, decimal? UpperExclusive, decimal Rate,
    decimal SupervisorMultiplier, bool Achieved);
public sealed record RewardBand(string Name, int Minimum, decimal Multiplier, decimal Amount, bool Achieved);
public sealed record RewardBreakdown(int Count, IReadOnlyList<RewardBand> Levels, decimal Amount);
public sealed record Calculation(IReadOnlyList<CommissionBand> Bands, string? Level, decimal? EffectiveRate,
    decimal? Commission, RewardBreakdown Retail, RewardBreakdown Wholesale, decimal? Benefits, decimal? Supervisor);

public sealed partial class CommissionEngine
{
    public const string Version = "1.0.0";
    private readonly ISupervisorRule? supervisor;
    public FinancialPolicy Policy { get; }
    public bool CanFinalize => Policy.CanFinalize(supervisor);

    public CommissionEngine(FinancialPolicy? policy = null, ISupervisorRule? supervisor = null)
    {
        Policy = policy ?? FinancialPolicy.Pending;
        this.supervisor = supervisor;
    }

    public Calculation Calculate(MethodRules method, StandardValues standard, PerformanceInput input)
    {
        Validation.Require(new MethodRulesValidator(), method);
        Validation.Require(new StandardValuesValidator(), standard);
        Validation.Require(new PerformanceValidator(), input);

        var sale = Period(method.Commission, standard, input);
        RewardBreakdown retail = Reward(method.Retail, standard.RetailReward, input.RetailCount);
        RewardBreakdown wholesale = Reward(method.Wholesale, standard.WholesaleReward, input.WholesaleCount);
        return new Calculation(sale.Bands, sale.Level, sale.Rate, sale.Amount, retail, wholesale,
            sale.Amount + retail.Amount + wholesale.Amount, sale.Supervisor);
    }

    private (CommissionBand[] Bands, string? Level, decimal? Rate, decimal? Amount, decimal? Supervisor, decimal? SupervisorRate)
        Period(IReadOnlyList<CommissionRule> levels, StandardValues standard, PerformanceInput input, bool legacySupervisor = true)
    {
        CommissionRule[] rules = levels.OrderBy(x => x.SalesMultiplier).ToArray();
        decimal[] thresholds = rules.Select(x => standard.SalesTarget * x.SalesMultiplier / 100).ToArray();
        int reached = Array.FindLastIndex(thresholds, x => x <= input.Sales);
        if (reached < 0 && Policy.BelowThreshold == BelowThreshold.LowestLevel)
            reached = 0;

        CommissionBand[] bands = rules.Select((rule, index) => new CommissionBand(rule.Name,
            thresholds[index], index + 1 < rules.Length ? thresholds[index + 1] : null,
            standard.Rate * rule.CommissionMultiplier / 100, rule.SupervisorMultiplier, reached == index)).ToArray();

        CommissionBand? achieved = reached < 0 ? null : bands[reached];
        decimal? rate = achieved?.Rate ?? (Policy.BelowThreshold == BelowThreshold.Zero ? 0m : null);
        decimal? commission = rate.HasValue ? Policy.Payable(input.Sales * rate.Value / 100) : null;
        decimal? supervisorAmount = legacySupervisor && CanFinalize ? Policy.Payable(supervisor!.Calculate(standard, input, achieved)) : null;
        if (supervisorAmount < 0)
            throw new BusinessException(EditionText.Get("TheSupervisorCommissionAmountIsInvalid"));

        decimal? supervisorRate = legacySupervisor && Policy.SupervisorRuleId == StandardRateSupervisorRule.Version
            ? StandardRateSupervisorRule.EffectiveRate(standard.Rate, achieved) : null;
        return (bands, achieved?.Name, rate, commission, supervisorAmount, supervisorRate);
    }

    private RewardBreakdown Reward(IReadOnlyList<RewardRule> rules, long standardAmount, int count)
    {
        RewardRule[] sorted = rules.OrderBy(x => x.MinimumCount).ToArray();
        int reached = Array.FindLastIndex(sorted, x => x.MinimumCount <= count);
        var bands = sorted.Select((x, i) => new RewardBand(x.Name, x.MinimumCount, x.Multiplier,
            Policy.Payable(standardAmount * x.Multiplier / 100), i == reached)).ToArray();
        return new RewardBreakdown(count, bands, reached < 0 ? 0 : bands[reached].Amount);
    }
}
