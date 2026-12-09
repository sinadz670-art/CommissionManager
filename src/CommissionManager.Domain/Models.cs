namespace CommissionManager.Domain;

public enum RewardKind { Retail, Wholesale }
public enum SellerStatus { Active, Inactive, Archived }
public enum PeriodStatus { Draft, Finalized }

public static class FinancialLimits
{
    public const long MaxInput = 999_999_999_999_999;
    public const decimal MaxPercentage = 10_000m;
    public const long RateScale = 10_000;
    public const string Standard = "Standard Tier";

    public static long EncodeRate(decimal percent)
    {
        if (percent is < 0 or > MaxPercentage || decimal.Truncate(percent * RateScale) != percent * RateScale)
            throw new ArgumentException("The percentage must be between 0 and 10,000, with up to four decimal places.");
        return decimal.ToInt64(percent * RateScale);
    }

    public static decimal DecodeRate(long rate) => (decimal)rate / RateScale;
}

public sealed record CommissionRule(string Name, decimal SalesMultiplier, decimal CommissionMultiplier, decimal SupervisorMultiplier);
public sealed record RewardRule(string Name, int MinimumCount, decimal Multiplier);
public sealed record MethodRules(IReadOnlyList<CommissionRule> Commission, IReadOnlyList<RewardRule> Retail, IReadOnlyList<RewardRule> Wholesale)
{
    public IReadOnlyList<MethodComponent>? Components { get; init; }
    public static MethodRules Configured(IReadOnlyList<MethodComponent> components) => new([], [], []) { Components = components };
}
public sealed record StandardValues(long SalesTarget, decimal Rate, long RetailReward, long WholesaleReward);
public sealed record PerformanceInput(long Sales, int Customers, int Invoices, int RetailCount, int WholesaleCount);

public sealed record MethodOption(long Id, string Name, bool Archived, long VersionId, int Version)
{
    public CurrencyDefinition Currency { get; init; } = CurrencyDefinition.Legacy;
    public string Label => $"{Name} [{Currency.Code}]" + (Archived ? " — Archived" : "");
}

public sealed record MethodDetails(MethodOption Method, MethodRules Rules);
public sealed record SellerDetails(long Id, string Name, string Alias, string Code, int Customers, SellerStatus Status, long MethodId, StandardValues Standard)
{
    public IReadOnlyList<ComponentStandard>? ComponentDefaults { get; init; }
}
public sealed record PeriodDetails(long Id, int Year, int Month, string Campaign, DateOnly Start, DateOnly End, string Notes,
    PeriodStatus Status = PeriodStatus.Draft, int Revision = 1, long? PreviousPeriodId = null, DateTimeOffset? FinalizedAt = null)
{
    public CurrencyDefinition Currency { get; init; } = CurrencyDefinition.Legacy;
}
public sealed record Participant(long Id, long PeriodId, long SellerId, string Name, string Alias, string Code, int Customers,
    long MethodVersionId, string Method, int MethodVersion, StandardValues Standard, PerformanceInput Input);

public sealed class BusinessException(string message) : Exception(message);
