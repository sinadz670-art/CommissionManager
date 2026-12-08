using Microsoft.EntityFrameworkCore;

namespace CommissionManager.Infrastructure;

internal sealed class CommissionDb(DbContextOptions<CommissionDb> options) : DbContext(options)
{
    internal DbSet<MethodEntity> CommissionMethods => Set<MethodEntity>();
    internal DbSet<VersionEntity> CommissionMethodVersions => Set<VersionEntity>();
    internal DbSet<LevelEntity> CommissionLevels => Set<LevelEntity>();
    internal DbSet<RewardEntity> RewardLevels => Set<RewardEntity>();
    internal DbSet<SellerEntity> Sellers => Set<SellerEntity>();
    internal DbSet<SettingsEntity> SellerSettings => Set<SettingsEntity>();
    internal DbSet<PeriodEntity> SalesPeriods => Set<PeriodEntity>();
    internal DbSet<PerformanceEntity> SellerPerformances => Set<PerformanceEntity>();
    internal DbSet<CommissionResultEntity> CommissionResults => Set<CommissionResultEntity>();
    internal DbSet<SupervisorResultEntity> SupervisorResults => Set<SupervisorResultEntity>();
    internal DbSet<SnapshotEntity> CalculationSnapshots => Set<SnapshotEntity>();
    internal DbSet<AuditEntity> AuditLogs => Set<AuditEntity>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        ComponentSchema.Configure(model);
        model.Entity<MethodEntity>().ToTable("CommissionMethods");
        model.Entity<VersionEntity>().ToTable("CommissionMethodVersions");
        model.Entity<LevelEntity>().ToTable("CommissionLevels");
        model.Entity<RewardEntity>().ToTable("RewardLevels");
        model.Entity<SellerEntity>().ToTable("Sellers");
        model.Entity<SettingsEntity>().ToTable("SellerSettings");
        model.Entity<PeriodEntity>().ToTable("SalesPeriods");
        model.Entity<PerformanceEntity>().ToTable("SellerPerformances");
        model.Entity<CommissionResultEntity>().ToTable("CommissionResults");
        model.Entity<SupervisorResultEntity>().ToTable("SupervisorResults");
        model.Entity<SnapshotEntity>().ToTable("CalculationSnapshots");
        model.Entity<AuditEntity>().ToTable("AuditLogs");
        model.Entity<MethodEntity>().HasIndex(x => x.NameKey).IsUnique();
        model.Entity<VersionEntity>().HasIndex(x => new { x.MethodId, x.Number }).IsUnique();
        model.Entity<VersionEntity>().HasOne<MethodEntity>().WithMany().HasForeignKey(x => x.MethodId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<VersionEntity>().HasMany(x => x.Levels).WithOne().HasForeignKey(x => x.VersionId);
        model.Entity<VersionEntity>().HasMany(x => x.Rewards).WithOne().HasForeignKey(x => x.VersionId);
        model.Entity<LevelEntity>().HasIndex(x => new { x.VersionId, x.SalesMultiplier }).IsUnique();
        model.Entity<RewardEntity>().HasIndex(x => new { x.VersionId, x.Kind, x.MinimumCount }).IsUnique();

        model.Entity<SellerEntity>().HasIndex(x => x.CodeKey).IsUnique();
        model.Entity<SettingsEntity>().HasKey(x => x.SellerId);
        model.Entity<SellerEntity>().HasOne(x => x.Settings).WithOne().HasForeignKey<SettingsEntity>(x => x.SellerId);
        model.Entity<SettingsEntity>().HasOne<MethodEntity>().WithMany().HasForeignKey(x => x.MethodId).OnDelete(DeleteBehavior.Restrict);

        model.Entity<PeriodEntity>().HasIndex(x => new { x.Year, x.Month, x.Start });
        model.Entity<PeriodEntity>().HasIndex(x => x.PreviousPeriodId).IsUnique();
        model.Entity<PeriodEntity>().HasOne<PeriodEntity>().WithMany().HasForeignKey(x => x.PreviousPeriodId).OnDelete(DeleteBehavior.Restrict);

        model.Entity<PerformanceEntity>().HasIndex(x => new { x.PeriodId, x.SellerId }).IsUnique();
        model.Entity<PerformanceEntity>().HasOne<PeriodEntity>().WithMany().HasForeignKey(x => x.PeriodId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<PerformanceEntity>().HasOne<SellerEntity>().WithMany().HasForeignKey(x => x.SellerId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<PerformanceEntity>().HasOne(x => x.Version).WithMany().HasForeignKey(x => x.MethodVersionId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<CommissionResultEntity>().HasKey(x => x.PerformanceId);
        model.Entity<CommissionResultEntity>().HasOne<PerformanceEntity>().WithOne()
            .HasForeignKey<CommissionResultEntity>(x => x.PerformanceId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<SupervisorResultEntity>().HasKey(x => x.PerformanceId);
        model.Entity<SupervisorResultEntity>().HasOne<PerformanceEntity>().WithOne()
            .HasForeignKey<SupervisorResultEntity>(x => x.PerformanceId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<SnapshotEntity>().HasKey(x => x.PerformanceId);
        model.Entity<SnapshotEntity>().HasOne<PerformanceEntity>().WithOne()
            .HasForeignKey<SnapshotEntity>(x => x.PerformanceId).OnDelete(DeleteBehavior.Restrict);
    }
}
