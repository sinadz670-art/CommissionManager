using CommissionManager.Domain;
using CommissionManager.Engine;

namespace CommissionManager.Application;

public sealed record SellerReport(PeriodDetails Period, Participant Seller, MethodRules Rules, Calculation Calculation,
    FinancialPolicy Policy, string EngineVersion)
{
    public int SchemaVersion { get; init; } = 1;
    public IReadOnlyList<ComponentResult>? Components { get; init; }
    public long? SalesForDashboard
    {
        get
        {
            if (Components is null) return Seller.Input.Sales;
            var sales = Components.Where(x => x.Type == ComponentType.PeriodCommission).Take(2).ToArray();
            return sales.Length == 1 ? sales[0].Assignment.Actual.Sales : null;
        }
    }
}
public sealed record PeriodReport(PeriodDetails Period, IReadOnlyList<SellerReport> Sellers)
{
    public bool HasAmbiguousSales => Sellers.Any(x => x.Components?.Count(c => c.Type == ComponentType.PeriodCommission) > 1);
    public decimal Sales => Sellers.Sum(x => (decimal)(x.SalesForDashboard ?? 0));
    public decimal ProductSales => Sellers.Sum(x => x.Components?.Where(c => c.Type == ComponentType.ProductSales).Sum(c => c.Amount ?? 0) ?? 0);
    public bool HasProducts => Sellers.Any(x => x.Components?.Any(c => c.Type == ComponentType.ProductSales) == true);
    public decimal? Commission => Sum(x => x.Calculation.Commission);
    public decimal Retail => Sellers.Sum(x => x.Calculation.Retail.Amount);
    public decimal Wholesale => Sellers.Sum(x => x.Calculation.Wholesale.Amount);
    public decimal? Supervisor => Sum(x => x.Calculation.Supervisor);
    public decimal? Benefits => Sum(x => x.Calculation.Benefits);
    public decimal? TotalPayable => Benefits + Supervisor;
    private decimal? Sum(Func<SellerReport, decimal?> selector) =>
        Sellers.All(x => selector(x).HasValue) ? Sellers.Sum(selector) : null;
}
public sealed record HistorySummary(PeriodDetails Period, string Name, string Code, long? Sales, decimal? Benefits);
public sealed record AuditEntry(DateTimeOffset At, string Operation, string Subject, string Detail);

public interface ICommissionStore
{
    Task<IReadOnlyList<MethodOption>> Methods();
    Task<MethodDetails> Method(long id);
#if INTERNATIONAL_EDITION
    Task<long> SaveMethod(long id, string name, MethodRules rules, long expectedVersion = 0, CurrencyDefinition? currency = null);
#else
    Task<long> SaveMethod(long id, string name, MethodRules rules, long expectedVersion = 0);
#endif
    Task ArchiveMethod(long id);
    Task DeleteMethod(long id);
    Task<IReadOnlyList<SellerDetails>> Sellers();
    Task<long> SaveSeller(SellerDetails seller);
    Task<IReadOnlyList<PeriodDetails>> Periods(long? sellerId = null);
    Task<long> SavePeriod(PeriodDetails period);
    Task<IReadOnlyList<Participant>> Participants(long periodId);
    Task<int> AddParticipants(long periodId, IReadOnlyCollection<long>? sellerIds = null);
    Task SavePerformance(long periodId, long participantId, PerformanceInput input);
    Task<IReadOnlyList<AssignedComponent>> ParticipationComponents(long periodId, long participantId);
    Task SaveComponentPerformance(long periodId, long participantId, int customers, int invoices, IReadOnlyList<ComponentInput> components);
    Task RenamePeriodComponent(long periodId, string componentId, string displayName);
    Task RemoveParticipant(long periodId, long participantId);
    Task<PeriodReport> Report(long periodId);
    Task FinalizePeriod(long periodId);
    Task<long> RevisePeriod(long periodId, string reason);
    Task<IReadOnlyList<HistorySummary>> CompareSeller(long sellerId);
    Task<IReadOnlyList<AuditEntry>> AuditTrail(int limit = 150);
}

public sealed record StorageInfo(string DatabasePath, long Bytes, string Migration);
public sealed record BackupEntry(string Path, DateTime Modified, long Bytes);
public interface ILocalStorage
{
    Task Initialize();
    Task<StorageInfo> Information();
    Task<string> Backup(string destination);
    Task<string?> DailyBackup(string destination, int retention, DateOnly date);
    Task<IReadOnlyList<BackupEntry>> Backups(string destination);
    Task Restore(string source);
}

public static class ApprovedRules
{
    public static CommissionEngine CreateEngine() => new(
        new FinancialPolicy("Owner clarification, 2026-12-06", CurrencyUnit.Rial, BelowThreshold.Zero,
            PayableRounding.AwayFromZero, 1, StandardRateSupervisorRule.Version, "75% × 1,000,000,000 = 750,000,000"),
        new StandardRateSupervisorRule());
}
