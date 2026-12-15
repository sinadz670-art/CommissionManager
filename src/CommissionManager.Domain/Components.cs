using System.Globalization;
using System.Text.Json.Serialization;

namespace CommissionManager.Domain;

public enum ComponentType { PeriodCommission, RetailRecruitmentReward, WholesaleRecruitmentReward, ProductSales }

public sealed record ProductLevel(string Name, int MinimumQuantity, long Reward);

public sealed record MethodComponent(string Id, ComponentType Type, string DisplayName,
    IReadOnlyList<CommissionRule> Commission, IReadOnlyList<RewardRule> Recruitment, IReadOnlyList<ProductLevel> Products)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool UsesRewardRate { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ComponentStandard? DefaultStandard { get; init; }

    // Null preserves legacy tier rules. Zero explicitly disables the share.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? SupervisorPercent { get; init; }

    [JsonIgnore]
    public bool HasSellerStandard => Type != ComponentType.ProductSales || UsesRewardRate;

    public static MethodComponent CreateForConfiguration(ComponentType type, string? displayName = null) =>
        Create(type, displayName) with { SupervisorPercent = 0, UsesRewardRate = type == ComponentType.ProductSales };

    public MethodComponent CopyForConfiguration(string displayName)
    {
        if (Type == ComponentType.ProductSales && !UsesRewardRate)
            return CreateForConfiguration(Type, displayName) with { SupervisorPercent = SupervisorPercent ?? 0 };
        string id = Guid.NewGuid().ToString("N");
        return this with { Id = id, DisplayName = displayName,
            DefaultStandard = DefaultStandard is { } standard ? standard with { ComponentId = id } : null };
    }

    public ComponentStandard? ResolveStandard(ComponentStandard? saved, ComponentStandard? legacy = null) =>
        HasSellerStandard ? saved ?? DefaultStandard ?? legacy : null;

    public ComponentStandard? LegacyStandard(long methodId, StandardValues values) =>
        Id != LegacyId(methodId, Type) ? null : Type switch
        {
            ComponentType.PeriodCommission => new(Id, values.SalesTarget, values.Rate),
            ComponentType.RetailRecruitmentReward => new(Id, Reward: values.RetailReward),
            ComponentType.WholesaleRecruitmentReward => new(Id, Reward: values.WholesaleReward),
            _ => null
        };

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
public sealed record AssignedComponent(MethodComponent Rule, ComponentStandard? Standard, ComponentInput Actual)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? SupervisorOverride { get; init; }

    [JsonIgnore]
    public decimal? SupervisorPercent => SupervisorOverride ?? Rule.SupervisorPercent;
}
