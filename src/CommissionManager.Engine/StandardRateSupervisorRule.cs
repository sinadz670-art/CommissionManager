using CommissionManager.Domain;

namespace CommissionManager.Engine;

public sealed class StandardRateSupervisorRule : ISupervisorRule
{
    public const string Version = "standard-rate-per-seller-v1";
    public string Id => Version;

    public decimal Calculate(StandardValues standard, PerformanceInput input, CommissionBand? achieved)
    {
        if (achieved is null)
            return 0;
        decimal rate = standard.Rate * achieved.SupervisorMultiplier / 100;
        return input.Sales * rate / 100;
    }
}
