using System.Text.Json;
using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Engine;
using Microsoft.EntityFrameworkCore;

namespace CommissionManager.Infrastructure;

public sealed partial class CommissionStore
{
    public Task<PeriodReport> Report(long periodId) => Read(async db =>
    {
        var row = await FindPeriod(db, periodId);
        var period = ToPeriod(row);
        if (period.Status == PeriodStatus.Draft)
            return new PeriodReport(period, await Calculate(db, period));

        var snapshots = await db.SellerPerformances.Where(x => x.PeriodId == periodId).OrderBy(x => x.Name)
            .GroupJoin(db.CalculationSnapshots, x => x.Id, x => x.PerformanceId, (p, s) => new { p, s })
            .SelectMany(x => x.s.DefaultIfEmpty(), (x, s) => s == null ? null : s.ReportJson).ToListAsync();
        return new PeriodReport(period, snapshots.Select(ReadSnapshot).ToArray());
    });

    public Task FinalizePeriod(long periodId) => Write(async db =>
    {
        var row = await Draft(db, periodId);
        if (!engine.CanFinalize)
            throw new BusinessException("قواعد مالی لازم برای نهایی‌سازی تأیید نشده‌اند.");

        var period = ToPeriod(row) with { Status = PeriodStatus.Finalized, FinalizedAt = DateTimeOffset.UtcNow };
        var reports = await Calculate(db, period);
        if (reports.Count == 0) throw new BusinessException("حداقل یک فروشنده را به دوره اضافه کنید.");
        foreach (var report in reports)
        {
            long id = report.Seller.Id;
            var result = report.Calculation;
            long nonProduct = Whole(result.Commission + result.Retail.Amount + result.Wholesale.Amount);
            db.CommissionResults.Add(new CommissionResultEntity
            {
                PerformanceId = id, Commission = Whole(result.Commission), Retail = Whole(result.Retail.Amount),
                Wholesale = Whole(result.Wholesale.Amount), Benefits = nonProduct, Product = Whole(result.Benefits) - nonProduct
            });
            db.SupervisorResults.Add(new SupervisorResultEntity { PerformanceId = id, Amount = Whole(result.Supervisor) });
            if (report.Components is { } components)
                db.Set<ComponentPayableEntity>().AddRange(components.Select(component => new ComponentPayableEntity
                {
                    PerformanceId = id, ComponentId = component.Assignment.Rule.Id, Amount = Whole(component.Amount),
                    Supervisor = component.SupervisorAmount is decimal supervisor ? Whole(supervisor) : null
                }));
            db.CalculationSnapshots.Add(new SnapshotEntity { PerformanceId = id, ReportJson = JsonSerializer.Serialize(report) });
        }
        await db.SaveChangesAsync();
        row.Status = period.Status;
        row.FinalizedAt = period.FinalizedAt;
        string versions = string.Join(", ", reports.Select(x => x.EngineVersion).Distinct());
        Audit(db, "نهایی‌سازی دوره", $"دوره {row.Id}", $"نسخه موتور {versions} | {engine.Policy.ApprovalReference}");
    });

    public Task<long> RevisePeriod(long periodId, string reason) => Write(async db =>
    {
        reason = reason.Trim();
        if (reason.Length is < 1 or > 1000) throw new BusinessException("دلیل اصلاح را وارد کنید.");
        var previous = await FindPeriod(db, periodId);
        if (previous.Status != PeriodStatus.Finalized) throw new BusinessException("اصلاح فقط از دوره نهایی امکان‌پذیر است.");
        if (await db.SalesPeriods.AnyAsync(x => x.PreviousPeriodId == periodId))
            throw new BusinessException("این دوره قبلاً نسخه اصلاحی دارد. آخرین نسخه را انتخاب کنید.");

        var revision = new PeriodEntity
        {
            Year = previous.Year, Month = previous.Month, Campaign = previous.Campaign, Start = previous.Start,
            End = previous.End, Notes = previous.Notes, Revision = checked(previous.Revision + 1), PreviousPeriodId = previous.Id
        };
        db.SalesPeriods.Add(revision);
        await db.SaveChangesAsync();
        var participants = await db.SellerPerformances.AsNoTracking().Include(x => x.Components).Where(x => x.PeriodId == periodId).ToListAsync();
        foreach (var item in participants)
        {
            item.Id = 0;
            item.PeriodId = revision.Id;
            item.Components = item.Components.Select(x => new PerformanceComponentEntity
            {
                ComponentId = x.ComponentId, VersionId = x.VersionId, Target = x.Target, Rate = x.Rate, Reward = x.Reward,
                Sales = x.Sales, Quantity = x.Quantity
            }).ToList();
            db.SellerPerformances.Add(item);
        }
        var aliases = await Names(db, periodId);
        db.Set<PeriodComponentNameEntity>().AddRange(aliases.Select(x =>
            new PeriodComponentNameEntity { PeriodId = revision.Id, ComponentId = x.Key, DisplayName = x.Value }));
        Audit(db, "ایجاد نسخه اصلاحی", $"دوره {revision.Id}", $"دوره {periodId} | {reason}");
        return revision.Id;
    });

    public Task<IReadOnlyList<HistorySummary>> CompareSeller(long sellerId) => Read<IReadOnlyList<HistorySummary>>(async db =>
    {
        var entries = await (from performance in db.SellerPerformances
            join period in db.SalesPeriods on performance.PeriodId equals period.Id
            join result in db.CommissionResults on performance.Id equals result.PerformanceId into results
            from result in results.DefaultIfEmpty()
            where performance.SellerId == sellerId
            orderby period.Start descending, period.Id descending
            let actualSales = from actual in performance.Components
                              join component in db.Set<ComponentEntity>()
                              on new { actual.VersionId, actual.ComponentId } equals new { component.VersionId, component.ComponentId }
                              where component.Type == ComponentType.PeriodCommission
                              select (long?)actual.Sales
            select new { Period = period, performance.Name, performance.Code,
                Sales = performance.Version.Dynamic ? (actualSales.Count() == 1 ? actualSales.FirstOrDefault() : null) : performance.Sales,
                Benefits = result == null ? (long?)null : result.Benefits + result.Product }).ToListAsync();
        return entries.Select(x => new HistorySummary(ToPeriod(x.Period), x.Name, x.Code, x.Sales, x.Benefits)).ToArray();
    });

    public Task<IReadOnlyList<AuditEntry>> AuditTrail(int limit = 150) => Read<IReadOnlyList<AuditEntry>>(async db =>
        await db.AuditLogs.OrderByDescending(x => x.Id).Take(Math.Clamp(limit, 1, 1000)).Select(x => new AuditEntry(x.At, x.Operation, x.Subject, x.Detail)).ToListAsync());

    private async Task<IReadOnlyList<SellerReport>> Calculate(CommissionDb db, PeriodDetails period)
    {
        var participants = await db.SellerPerformances.AsNoTracking().Include(x => x.Version).Include(x => x.Components)
            .Where(x => x.PeriodId == period.Id).OrderBy(x => x.Name).ToListAsync();
        var versionIds = participants.Select(x => x.MethodVersionId).Distinct().ToArray();
        var versions = await VersionWithRules(db).AsNoTracking().Where(x => versionIds.Contains(x.Id)).ToListAsync();
        var assignedVersions = versions.ToDictionary(x => x.Id);
        var aliases = await Names(db, period.Id);
        return participants.Select(x =>
        {
            Participant seller = ToParticipant(x);
            var version = assignedVersions[seller.MethodVersionId];
            MethodRules method = Rules(version);
            if (version.Dynamic || version.Components.Any(c => aliases.ContainsKey(c.ComponentId)))
            {
                var results = engine.CalculateComponents(Assigned(x, version, aliases));
                decimal? Sum(IEnumerable<ComponentResult> components, Func<ComponentResult, decimal?> selector)
                {
                    var amounts = components.Select(selector).ToArray();
                    return amounts.All(x => x.HasValue) ? amounts.Sum() : null;
                }
                var sales = results.Where(c => c.Type == ComponentType.PeriodCommission).ToArray();
                var retail = results.Where(c => c.Type == ComponentType.RetailRecruitmentReward).Sum(c => c.Amount ?? 0);
                var wholesale = results.Where(c => c.Type == ComponentType.WholesaleRecruitmentReward).Sum(c => c.Amount ?? 0);
                var totals = new Calculation([], null, null, Sum(sales, c => c.Amount), new(0, [], retail),
                    new(0, [], wholesale), Sum(results, c => c.Amount), Sum(sales, c => c.SupervisorAmount));
                return new SellerReport(period, seller, method, totals, engine.Policy, CommissionEngine.ComponentVersion)
                { SchemaVersion = 2, Components = results };
            }
            return new SellerReport(period, seller, method, engine.Calculate(method, seller.Standard, seller.Input), engine.Policy,
                CommissionEngine.Version);
        }).ToArray();
    }

    private static SellerReport ReadSnapshot(string? json)
    {
        if (json is null) throw new InvalidDataException("تصویر محاسبات دوره کامل نیست.");
        var report = JsonSerializer.Deserialize<SellerReport>(json);
        return report is { SchemaVersion: 1 } or { SchemaVersion: 2, Components: not null }
            ? report : throw new InvalidDataException("نسخه تصویر محاسبات دوره معتبر نیست.");
    }

    private static long Whole(decimal? amount)
    {
        if (amount is null || amount < 0 || amount > long.MaxValue || decimal.Truncate(amount.Value) != amount)
            throw new BusinessException("مبلغ قابل ذخیره به ریال صحیح نیست.");
        return decimal.ToInt64(amount.Value);
    }
}
