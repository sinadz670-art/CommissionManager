using CommissionManager.Domain;

namespace CommissionManager.Engine;

public sealed class StandardRateSupervisorRule : ISupervisorRule
{
    public const string Version = "standard-rate-per-seller-v1";
    public string Id => Version;

    public static decimal EffectiveRate(decimal standardRate, CommissionBand? achieved) =>
        achieved is null ? 0m : standardRate * achieved.SupervisorMultiplier / 100;

    public decimal Calculate(StandardValues standard, PerformanceInput input, CommissionBand? achieved) =>
        input.Sales * EffectiveRate(standard.Rate, achieved) / 100;
}
