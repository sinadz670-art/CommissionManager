using System.Globalization;

namespace CommissionManager.Domain;

public enum ComponentType { PeriodCommission, RetailRecruitmentReward, WholesaleRecruitmentReward, ProductSales }

public sealed record ProductLevel(string Name, int MinimumQuantity, long Reward);

public sealed record MethodComponent(string Id, ComponentType Type, string DisplayName,
    IReadOnlyList<CommissionRule> Commission, IReadOnlyList<RewardRule> Recruitment, IReadOnlyList<ProductLevel> Products)
{
    public static MethodComponent Create(ComponentType type, string? displayName = null) =>
        new(Guid.NewGuid().ToString("N"), type, displayName ?? Label(type), [], [], []);

    public static string Label(ComponentType type) => type switch
    {
        ComponentType.PeriodCommission => EditionText.Get("SalesCommission"),
        ComponentType.RetailRecruitmentReward => EditionText.Get("RetailRecruitmentReward"),
        ComponentType.WholesaleRecruitmentReward => EditionText.Get("WholesaleRecruitmentReward"),
        ComponentType.ProductSales => EditionText.Get("ProductSalesReward"),
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    public static string LegacyId(long method, ComponentType type) =>
        $"{method.ToString(CultureInfo.InvariantCulture)}:{(int)type}";

    public static IReadOnlyList<MethodComponent> FromLegacy(long method, MethodRules rules) =>
    [
        new(LegacyId(method, ComponentType.PeriodCommission), ComponentType.PeriodCommission,
            Label(ComponentType.PeriodCommission), rules.Commission, [], []),
        new(LegacyId(method, ComponentType.RetailRecruitmentReward), ComponentType.RetailRecruitmentReward,
            Label(ComponentType.RetailRecruitmentReward), [], rules.Retail, []),
        new(LegacyId(method, ComponentType.WholesaleRecruitmentReward), ComponentType.WholesaleRecruitmentReward,
            Label(ComponentType.WholesaleRecruitmentReward), [], rules.Wholesale, [])
    ];
}

public sealed record ComponentStandard(string ComponentId, long? SalesTarget = null, decimal? Rate = null, long? Reward = null);
public sealed record ComponentInput(string ComponentId, long Sales = 0, int Quantity = 0);
public sealed record AssignedComponent(MethodComponent Rule, ComponentStandard? Standard, ComponentInput Actual);
