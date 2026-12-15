using CommissionManager.Domain;
using Microsoft.EntityFrameworkCore;

namespace CommissionManager.Infrastructure;

internal sealed class ComponentEntity
{
    public long VersionId { get; set; }
    public string ComponentId { get; set; } = "";
    public ComponentType Type { get; set; }
    public string DisplayName { get; set; } = "";
    public int Position { get; set; }
    public long? SupervisorPercent { get; set; }
    public long? DefaultTarget { get; set; }
    public long? DefaultRate { get; set; }
    public long? DefaultReward { get; set; }
    public bool UsesRewardRate { get; set; }
    public List<ComponentLevelEntity> Levels { get; set; } = [];
}

internal sealed class ComponentLevelEntity
{
    public long VersionId { get; set; }
    public string ComponentId { get; set; } = "";
    public int Position { get; set; }
    public string Name { get; set; } = "";
    public long Threshold { get; set; }
    public long Value { get; set; }
    public long Supervisor { get; set; }
}

internal sealed class ComponentDefaultEntity
{
    public long SellerId { get; set; }
    public string ComponentId { get; set; } = "";
    public long? Target { get; set; }
    public long? Rate { get; set; }
    public long? Reward { get; set; }
}

internal sealed class PerformanceComponentEntity
{
    public long PerformanceId { get; set; }
    public long VersionId { get; set; }
    public string ComponentId { get; set; } = "";
    public long? Target { get; set; }
    public long? Rate { get; set; }
    public long? Reward { get; set; }
    public long Sales { get; set; }
    public int Quantity { get; set; }
}

internal sealed class PeriodComponentNameEntity
{
    public long PeriodId { get; set; }
    public string ComponentId { get; set; } = "";
    public string DisplayName { get; set; } = "";
}

internal sealed class ComponentPayableEntity
{
    public long PerformanceId { get; set; }
    public string ComponentId { get; set; } = "";
    public long Amount { get; set; }
    public long? Supervisor { get; set; }
}

internal static class ComponentSchema
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<ComponentEntity>(b =>
        {
            b.ToTable("MethodComponents");
            b.HasKey(x => new { x.VersionId, x.ComponentId });
            b.HasOne<VersionEntity>().WithMany(x => x.Components).HasForeignKey(x => x.VersionId);
            b.HasIndex(x => new { x.VersionId, x.Position }).IsUnique();
        });
        model.Entity<ComponentLevelEntity>(b =>
        {
            b.ToTable("ComponentLevels");
            b.HasKey(x => new { x.VersionId, x.ComponentId, x.Position });
            b.HasOne<ComponentEntity>().WithMany(x => x.Levels).HasForeignKey(x => new { x.VersionId, x.ComponentId });
            b.HasIndex(x => new { x.VersionId, x.ComponentId, x.Threshold }).IsUnique();
        });
        model.Entity<ComponentDefaultEntity>(b =>
        {
            b.ToTable("SellerComponentDefaults");
            b.HasKey(x => new { x.SellerId, x.ComponentId });
            b.HasOne<SettingsEntity>().WithMany(x => x.ComponentDefaults).HasForeignKey(x => x.SellerId);
        });
        model.Entity<PerformanceComponentEntity>(b =>
        {
            b.ToTable("PerformanceComponents");
            b.HasKey(x => new { x.PerformanceId, x.ComponentId });
            b.HasOne<PerformanceEntity>().WithMany(x => x.Components).HasForeignKey(x => x.PerformanceId);
            b.HasOne<ComponentEntity>().WithMany().HasForeignKey(x => new { x.VersionId, x.ComponentId }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<PeriodComponentNameEntity>(b =>
        {
            b.ToTable("PeriodComponentNames");
            b.HasKey(x => new { x.PeriodId, x.ComponentId });
            b.HasOne<PeriodEntity>().WithMany().HasForeignKey(x => x.PeriodId);
        });
        model.Entity<ComponentPayableEntity>(b =>
        {
            b.ToTable("ComponentPayables");
            b.HasKey(x => new { x.PerformanceId, x.ComponentId });
            b.HasOne<PerformanceEntity>().WithMany().HasForeignKey(x => x.PerformanceId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
