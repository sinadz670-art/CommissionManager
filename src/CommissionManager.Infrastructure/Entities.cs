using CommissionManager.Domain;

namespace CommissionManager.Infrastructure;

internal sealed class MethodEntity
{
#if INTERNATIONAL_EDITION
    public string? CurrencyJson { get; set; }
#endif
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string NameKey { get; set; } = "";
    public bool Archived { get; set; }
}
internal sealed class VersionEntity
{
    public long Id { get; set; }
    public long MethodId { get; set; }
    public string Name { get; set; } = "";
    public int Number { get; set; }
    public bool Dynamic { get; set; }
    public List<ComponentEntity> Components { get; set; } = [];
    public List<LevelEntity> Levels { get; set; } = [];
    public List<RewardEntity> Rewards { get; set; } = [];
}
internal sealed class LevelEntity
{
    public long Id { get; set; }
    public long VersionId { get; set; }
    public int Position { get; set; }
    public string Name { get; set; } = "";
    public long SalesMultiplier { get; set; }
    public long CommissionMultiplier { get; set; }
    public long SupervisorMultiplier { get; set; }
}
internal sealed class RewardEntity
{
    public long Id { get; set; }
    public long VersionId { get; set; }
    public RewardKind Kind { get; set; }
    public int Position { get; set; }
    public string Name { get; set; } = "";
    public int MinimumCount { get; set; }
    public long Multiplier { get; set; }
}
internal sealed class SellerEntity
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Alias { get; set; } = "";
    public string Code { get; set; } = "";
    public string CodeKey { get; set; } = "";
    public int Customers { get; set; }
    public SellerStatus Status { get; set; }
    public SettingsEntity Settings { get; set; } = null!;
}
internal sealed class SettingsEntity
{
    public string? SupervisorOverridesJson { get; set; }
    public List<ComponentDefaultEntity> ComponentDefaults { get; set; } = [];
    public long SellerId { get; set; }
    public long MethodId { get; set; }
    public long SalesTarget { get; set; }
    public long Rate { get; set; }
    public long RetailReward { get; set; }
    public long WholesaleReward { get; set; }
}
internal sealed class PeriodEntity
{
#if INTERNATIONAL_EDITION
    public string? CurrencyJson { get; set; }
#endif
    public long Id { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public string Campaign { get; set; } = "";
    public DateOnly Start { get; set; }
    public DateOnly End { get; set; }
    public string Notes { get; set; } = "";
    public PeriodStatus Status { get; set; }
    public int Revision { get; set; } = 1;
    public long? PreviousPeriodId { get; set; }
    public DateTimeOffset? FinalizedAt { get; set; }
}
internal sealed class PerformanceEntity
{
    public string? SupervisorOverridesJson { get; set; }
    public List<PerformanceComponentEntity> Components { get; set; } = [];
    public long Id { get; set; }
    public long PeriodId { get; set; }
    public long SellerId { get; set; }
    public string Name { get; set; } = "";
    public string Alias { get; set; } = "";
    public string Code { get; set; } = "";
    public int Customers { get; set; }
    public long MethodVersionId { get; set; }
    public VersionEntity Version { get; set; } = null!;
    public long SalesTarget { get; set; }
    public long Rate { get; set; }
    public long RetailReward { get; set; }
    public long WholesaleReward { get; set; }
    public long Sales { get; set; }
    public int PeriodCustomers { get; set; }
    public int Invoices { get; set; }
    public int RetailCount { get; set; }
    public int WholesaleCount { get; set; }
}
internal sealed class CommissionResultEntity
{
    public long PerformanceId { get; set; }
    public long Commission { get; set; }
    public long Product { get; set; }
    public long Retail { get; set; }
    public long Wholesale { get; set; }
    public long Benefits { get; set; }
}
internal sealed class SupervisorResultEntity
{
    public long PerformanceId { get; set; }
    public long Amount { get; set; }
}
internal sealed class SnapshotEntity
{
    public long PerformanceId { get; set; }
    public string ReportJson { get; set; } = "";
}
internal sealed class AuditEntity
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; }
    public string Operation { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Detail { get; set; } = "";
}
