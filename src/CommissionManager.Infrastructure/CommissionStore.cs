using System.Text.Json;
using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Engine;
using Microsoft.EntityFrameworkCore;

namespace CommissionManager.Infrastructure;

public sealed partial class CommissionStore(DatabaseLocation location, CommissionEngine engine) : ICommissionStore
{
    private Task<T> Read<T>(Func<CommissionDb, Task<T>> work) => location.Run(async () =>
    {
        await using var db = location.Open();
        db.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
        return await work(db);
    });

    private Task<T> Write<T>(Func<CommissionDb, Task<T>> work) => location.Run(async () =>
    {
        await using var db = location.Open();
        await using var transaction = await db.Database.BeginTransactionAsync();
        T result = await work(db);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return result;
    });

    private Task Write(Func<CommissionDb, Task> work) => Write(async db =>
    {
        await work(db);
        return true;
    });

    public Task<IReadOnlyList<MethodOption>> Methods() => Read<IReadOnlyList<MethodOption>>(async db =>
    {
        var methods = await db.CommissionMethods.OrderBy(x => x.Archived).ThenBy(x => x.Name).ToListAsync();
        var latest = await db.CommissionMethodVersions.GroupBy(x => x.MethodId)
            .Select(g => new { MethodId = g.Key, Number = g.Max(v => v.Number) })
            .Join(db.CommissionMethodVersions, g => new { g.MethodId, g.Number }, v => new { v.MethodId, v.Number },
                (g, v) => new { v.MethodId, v.Id, v.Number }).ToDictionaryAsync(x => x.MethodId);
#if INTERNATIONAL_EDITION
        return methods.Select(x => new MethodOption(x.Id, x.Name, x.Archived, latest[x.Id].Id, latest[x.Id].Number) { Currency = Currency(x.CurrencyJson) }).ToArray();
#else
        return methods.Select(x => new MethodOption(x.Id, x.Name, x.Archived, latest[x.Id].Id, latest[x.Id].Number)).ToArray();
#endif
    });

    public Task<MethodDetails> Method(long id) => Read(async db =>
    {
        var method = await FindMethod(db, id);
        var version = await VersionWithRules(db).Where(x => x.MethodId == id).OrderByDescending(x => x.Number).FirstAsync();
#if INTERNATIONAL_EDITION
        return new MethodDetails(new MethodOption(id, method.Name, method.Archived, version.Id, version.Number) { Currency = Currency(method.CurrencyJson) },
#else
        return new MethodDetails(new MethodOption(id, method.Name, method.Archived, version.Id, version.Number),
#endif
            Rules(version) with { Components = Components(version) });
    });

#if INTERNATIONAL_EDITION
    public Task<long> SaveMethod(long id, string name, MethodRules rules, long expectedVersion = 0, CurrencyDefinition? currency = null) => Write(async db =>
#else
    public Task<long> SaveMethod(long id, string name, MethodRules rules, long expectedVersion = 0) => Write(async db =>
#endif
    {
        name = name.Trim();
        if (name.Length is < 1 or > 120)
            throw new BusinessException(EditionText.Get("EnterACommissionMethodName"));
        bool dynamic = rules.Components is not null;
        if (dynamic)
        {
            rules = MethodRules.Configured(rules.Components!.Select(Normalize).ToArray());
            ComponentValidation.Rules(rules.Components!);
            var ids = rules.Components!.Select(x => x.Id).ToArray();
            var known = await (from component in db.Set<ComponentEntity>()
                join version in db.CommissionMethodVersions on component.VersionId equals version.Id
                where ids.Contains(component.ComponentId)
                select new { component.ComponentId, component.Type, version.MethodId }).Distinct().ToArrayAsync();
            if (known.Any(x => x.MethodId != id || rules.Components!.Single(c => c.Id == x.ComponentId).Type != x.Type))
                throw new BusinessException(EditionText.Get("AComponentIdentifierCannotChangeMethodOrCalculationType"));
        }
        else
        {
            rules = new MethodRules(rules.Commission.Select(x => x with { Name = x.Name.Trim() }).ToArray(),
                rules.Retail.Select(x => x with { Name = x.Name.Trim() }).ToArray(),
                rules.Wholesale.Select(x => x with { Name = x.Name.Trim() }).ToArray());
            Validation.Require(new MethodRulesValidator(), rules);
        }
        string key = SellerValidator.Key(name);
        if (await db.CommissionMethods.AnyAsync(x => x.Id != id && x.NameKey == key))
            throw new BusinessException(EditionText.Get("ACommissionMethodAlreadyHasThisName"));

        int number = 1;
        MethodEntity method;
        if (id == 0)
        {
#if INTERNATIONAL_EDITION
            method = new MethodEntity { CurrencyJson = EncodeCurrency(currency ?? CurrencyDefinition.Legacy) };
#else
            method = new MethodEntity();
#endif
            db.CommissionMethods.Add(method);
        }
        else
        {
            method = await FindMethod(db, id);
#if INTERNATIONAL_EDITION
            if (currency is not null && currency != Currency(method.CurrencyJson))
                throw new BusinessException("A saved method has a fixed currency. Create a separate method for another currency.");
#endif
            if (method.Archived) throw new BusinessException(EditionText.Get("AnArchivedMethodCannotBeEdited"));
            var latest = await db.CommissionMethodVersions.Where(x => x.MethodId == id).OrderByDescending(x => x.Number).FirstAsync();
            if (expectedVersion != latest.Id)
                throw new BusinessException(EditionText.Get("TheMethodVersionChangedReopenTheMethodAndTryAgain"));
            number = checked(latest.Number + 1);
        }
        method.Name = name;
        method.NameKey = key;
        await db.SaveChangesAsync();
        db.CommissionMethodVersions.Add(new VersionEntity
        {
            MethodId = method.Id, Name = name, Number = number, Dynamic = dynamic,
            Components = (rules.Components ?? MethodComponent.FromLegacy(method.Id, rules)).Select(ToEntity).ToList(),
            Levels = rules.Commission.Select((level, i) => new LevelEntity
            {
                Name = level.Name, Position = i, SalesMultiplier = FinancialLimits.EncodeRate(level.SalesMultiplier),
                CommissionMultiplier = FinancialLimits.EncodeRate(level.CommissionMultiplier),
                SupervisorMultiplier = FinancialLimits.EncodeRate(level.SupervisorMultiplier)
            }).ToList(),
            Rewards = ToRewards(rules.Retail, RewardKind.Retail).Concat(ToRewards(rules.Wholesale, RewardKind.Wholesale)).ToList()
        });
        Audit(db, EditionText.Get("SavedMethodVersion"), $"{EditionText.Get("Method")}{method.Id}", $"{name} | {number}");
        return method.Id;
    });

    public Task ArchiveMethod(long id) => Write(async db =>
    {
        var method = await FindMethod(db, id);
        if (method.Archived) return;
        method.Archived = true;
        Audit(db, EditionText.Get("ArchiveMethod"), $"{EditionText.Get("Method")}{id}", method.Name);
    });

    public Task DeleteMethod(long id) => Write(async db =>
    {
        var method = await FindMethod(db, id);
        if (await db.SellerSettings.AnyAsync(x => x.MethodId == id) ||
            await db.SellerPerformances.AnyAsync(x => x.Version.MethodId == id))
            throw new BusinessException(EditionText.Get("ThisMethodHasBeenUsedArchiveItToKeepItsHistory"));
        db.CommissionMethods.Remove(method);
        Audit(db, EditionText.Get("DeleteUnusedMethod"), $"{EditionText.Get("Method")}{id}", method.Name);
    });

    public Task<IReadOnlyList<SellerDetails>> Sellers() => Read<IReadOnlyList<SellerDetails>>(async db =>
        (await db.Sellers.Include(x => x.Settings).ThenInclude(x => x.ComponentDefaults).OrderBy(x => x.Name).ToListAsync()).Select(ToSeller).ToArray());

    public Task<long> SaveSeller(SellerDetails seller) => Write(async db =>
    {
        seller = seller with { Name = seller.Name.Trim(), Alias = seller.Alias.Trim(), Code = seller.Code.Trim() };
        Validation.Require(new SellerValidator(), seller);
        Validation.Require(new StandardValuesValidator(), seller.Standard);
        string key = SellerValidator.Key(seller.Code);
        if (await db.Sellers.AnyAsync(x => x.Id != seller.Id && x.CodeKey == key))
            throw new BusinessException(EditionText.Get("ThatSellerCodeIsAlreadyInUse"));
        var method = await FindMethod(db, seller.MethodId);

        var row = seller.Id == 0 ? new SellerEntity { Settings = new SettingsEntity() } :
            await db.Sellers.Include(x => x.Settings).ThenInclude(x => x.ComponentDefaults).SingleOrDefaultAsync(x => x.Id == seller.Id)
            ?? throw new BusinessException(EditionText.Get("TheSellerWasNotFound"));
        if (method.Archived && row.Settings.MethodId != method.Id)
            throw new BusinessException(EditionText.Get("ArchivedMethodsCannotBeAssignedToANewSeller"));
        var version = await VersionWithRules(db).Where(x => x.MethodId == method.Id).OrderByDescending(x => x.Number).FirstAsync();
        if (version.Dynamic && seller.ComponentDefaults is null)
            throw new BusinessException(EditionText.Get("EnterTheStandardValuesForTheCurrentMethodSComponents"));
        if (seller.Id != 0 && row.Settings.MethodId != method.Id)
        {
            var old = row.Settings;
            foreach (var type in new[] { ComponentType.PeriodCommission, ComponentType.RetailRecruitmentReward, ComponentType.WholesaleRecruitmentReward })
            {
                string id = MethodComponent.LegacyId(old.MethodId, type);
                if (old.ComponentDefaults.Any(x => x.ComponentId == id)) continue;
                var rule = MethodComponent.Create(type) with { Id = id };
                var value = LegacyStandard(rule, old.MethodId, old.SalesTarget, old.Rate, old.RetailReward, old.WholesaleReward)!;
                old.ComponentDefaults.Add(new ComponentDefaultEntity
                { ComponentId = id, Target = value.SalesTarget, Rate = value.Rate is decimal rate ? FinancialLimits.EncodeRate(rate) : null, Reward = value.Reward });
            }
        }
        if (seller.Id == 0) db.Sellers.Add(row);
        row.Name = seller.Name;
        row.Alias = seller.Alias;
        row.Code = seller.Code;
        row.CodeKey = key;
        row.Customers = seller.Customers;
        row.Status = seller.Status;
        row.Settings.MethodId = method.Id;
        row.Settings.SalesTarget = seller.Standard.SalesTarget;
        row.Settings.Rate = FinancialLimits.EncodeRate(seller.Standard.Rate);
        row.Settings.RetailReward = seller.Standard.RetailReward;
        row.Settings.WholesaleReward = seller.Standard.WholesaleReward;
        if (seller.ComponentDefaults is { } defaults)
        {
            var required = Components(version).Where(x => x.Type != ComponentType.ProductSales).ToArray();
            if (defaults.Count != required.Length || defaults.Select(x => x.ComponentId).Distinct().Count() != required.Length)
                throw new BusinessException(EditionText.Get("CompleteTheStandardValuesForTheCurrentMethod"));
            foreach (var rule in required)
            {
                var standard = defaults.SingleOrDefault(x => x.ComponentId == rule.Id);
                ComponentValidation.Standard(rule, standard);
                var entry = row.Settings.ComponentDefaults.SingleOrDefault(x => x.ComponentId == rule.Id);
                if (entry is null)
                {
                    entry = new ComponentDefaultEntity { ComponentId = rule.Id };
                    row.Settings.ComponentDefaults.Add(entry);
                }
                entry.Target = standard!.SalesTarget;
                entry.Rate = standard.Rate is decimal rate ? FinancialLimits.EncodeRate(rate) : null;
                entry.Reward = standard.Reward;
            }
        }
        await db.SaveChangesAsync();
        Audit(db, EditionText.Get("AddSeller_f0d1e2f1"), $"{EditionText.Get("Seller_be15e758")}{row.Id}", $"{row.Code} | {row.Status}");
        return row.Id;
    });

    public Task<IReadOnlyList<PeriodDetails>> Periods(long? sellerId = null) => Read<IReadOnlyList<PeriodDetails>>(async db =>
    {
        IQueryable<PeriodEntity> query = db.SalesPeriods;
        if (sellerId is long id)
            query = query.Where(x => db.SellerPerformances.Any(p => p.PeriodId == x.Id && p.SellerId == id));
        return (await query.OrderByDescending(x => x.Year).ThenByDescending(x => x.Month)
            .ThenByDescending(x => x.Start).ThenByDescending(x => x.Id).ToListAsync()).Select(ToPeriod).ToArray();
    });

    public Task<long> SavePeriod(PeriodDetails period) => Write(async db =>
    {
        period = period with { Campaign = period.Campaign.Trim(), Notes = period.Notes.Trim() };
        Validation.Require(new PeriodValidator(), period);
        if (EditionDates.YearMonth(period.Start) != (period.Year, period.Month))
            throw new BusinessException(EditionText.Get("ThePeriodYearAndMonthMustMatchTheStartDate"));
        var row = period.Id == 0 ? new PeriodEntity() : await Draft(db, period.Id);
#if INTERNATIONAL_EDITION
        if (row.Id == 0)
        {
            row.CurrencyJson = EncodeCurrency(period.Currency);
            db.SalesPeriods.Add(row);
        }
        else if (Currency(row.CurrencyJson) != period.Currency)
            throw new BusinessException("A saved period has a fixed currency. Create a new period to use another currency.");
#else
        if (row.Id == 0) db.SalesPeriods.Add(row);
#endif
        row.Year = period.Year;
        row.Month = period.Month;
        row.Campaign = period.Campaign;
        row.Start = period.Start;
        row.End = period.End;
        row.Notes = period.Notes;
        await db.SaveChangesAsync();
        Audit(db, EditionText.Get("SavedPeriod"), $"{EditionText.Get("Period_522fc87c")}{row.Id}", row.Campaign);
        return row.Id;
    });

    public Task<IReadOnlyList<Participant>> Participants(long periodId) => Read<IReadOnlyList<Participant>>(async db =>
    {
        await FindPeriod(db, periodId);
        return (await db.SellerPerformances.Include(x => x.Version).Where(x => x.PeriodId == periodId)
            .OrderBy(x => x.Name).ToListAsync()).Select(ToParticipant).ToArray();
    });

    public Task<int> AddParticipants(long periodId, IReadOnlyCollection<long>? sellerIds = null) => Write(async db =>
    {
#if INTERNATIONAL_EDITION
        var period = await Draft(db, periodId);
        var periodCurrency = Currency(period.CurrencyJson);
#else
        await Draft(db, periodId);
#endif
        var existing = await db.SellerPerformances.Where(x => x.PeriodId == periodId).Select(x => x.SellerId).ToListAsync();
        var query = db.Sellers.Include(x => x.Settings).ThenInclude(x => x.ComponentDefaults)
            .Where(s => s.Status == SellerStatus.Active && !existing.Contains(s.Id));
        if (sellerIds is not null)
            query = query.Where(s => sellerIds.Contains(s.Id));
        var candidates = await query.ToListAsync();
#if INTERNATIONAL_EDITION
        var assignedMethods = (await db.CommissionMethods.ToListAsync()).ToDictionary(x => x.Id);
        bool Compatible(SellerEntity seller) => Currency(assignedMethods[seller.Settings.MethodId].CurrencyJson).CompatibleWith(periodCurrency);
        if (sellerIds is not null && candidates.Any(seller => !Compatible(seller)))
            throw new BusinessException($"This seller requires an assigned commission method and defaults in {periodCurrency.Code}.");
        candidates = candidates.Where(Compatible).ToList();
#endif
        var methodIds = candidates.Select(s => s.Settings.MethodId).Distinct().ToArray();
        var latest = await db.CommissionMethodVersions.Where(v => methodIds.Contains(v.MethodId) &&
            db.CommissionMethods.Any(m => m.Id == v.MethodId && !m.Archived))
            .GroupBy(v => v.MethodId).Select(g => g.OrderByDescending(v => v.Number).First().Id).ToArrayAsync();
        var versions = await VersionWithRules(db).Where(v => latest.Contains(v.Id)).ToDictionaryAsync(v => v.MethodId);
        if (candidates.Any(s => !versions.ContainsKey(s.Settings.MethodId)))
            throw new BusinessException(EditionText.Get("ASellerSCommissionMethodIsArchivedChooseAnActiveMethodInSellerSet"));
        foreach (var seller in candidates)
        {
            var defaults = seller.Settings;
            var version = versions[defaults.MethodId];
            db.SellerPerformances.Add(new PerformanceEntity
            {
                PeriodId = periodId, SellerId = seller.Id, Name = seller.Name, Alias = seller.Alias, Code = seller.Code,
                Customers = seller.Customers, MethodVersionId = version.Id,
                SalesTarget = defaults.SalesTarget, Rate = defaults.Rate, RetailReward = defaults.RetailReward,
                WholesaleReward = defaults.WholesaleReward, Components = version.Dynamic ? CaptureComponents(version, defaults) : []
            });
        }
        if (candidates.Count > 0)
            Audit(db, EditionText.Get("AddedSellersToPeriod"), $"{EditionText.Get("Period_522fc87c")}{periodId}", string.Join(", ", candidates.Select(x => x.Code)));
        return candidates.Count;
    });

    public Task SavePerformance(long periodId, long participantId, PerformanceInput input) => Write(async db =>
    {
        await Draft(db, periodId);
        Validation.Require(new PerformanceValidator(), input);
        var row = await db.SellerPerformances.Include(x => x.Version).SingleOrDefaultAsync(x => x.Id == participantId && x.PeriodId == periodId)
            ?? throw new BusinessException(EditionText.Get("TheSellerPerformanceRecordWasNotFound"));
        if (row.Version.Dynamic) throw new BusinessException(EditionText.Get("UseTheAssignedComponentsToSavePeriodPerformance"));
        row.Sales = input.Sales;
        row.PeriodCustomers = input.Customers;
        row.Invoices = input.Invoices;
        row.RetailCount = input.RetailCount;
        row.WholesaleCount = input.WholesaleCount;
        Audit(db, EditionText.Get("SavedPerformance"), $"{EditionText.Get("Period_522fc87c")}{row.PeriodId}", row.Code);
    });

    public Task RemoveParticipant(long periodId, long participantId) => Write(async db =>
    {
        await Draft(db, periodId);
        var row = await db.SellerPerformances.SingleOrDefaultAsync(x => x.PeriodId == periodId && x.Id == participantId)
            ?? throw new BusinessException(EditionText.Get("TheSellerPerformanceRecordWasNotFound"));
        db.SellerPerformances.Remove(row);
        Audit(db, EditionText.Get("RemovedSellerFromDraft"), $"{EditionText.Get("Period_522fc87c")}{periodId}", row.Code);
    });

    private static Task<MethodEntity> FindMethod(CommissionDb db, long id) => Find(db.CommissionMethods, id, EditionText.Get("TheCommissionMethodWasNotFound"));
    private static Task<PeriodEntity> FindPeriod(CommissionDb db, long id) => Find(db.SalesPeriods, id, EditionText.Get("ThePeriodWasNotFound"));

    private static async Task<T> Find<T>(DbSet<T> set, long id, string message) where T : class =>
        await set.FindAsync(id) ?? throw new BusinessException(message);

    private static async Task<PeriodEntity> Draft(CommissionDb db, long id)
    {
        var period = await FindPeriod(db, id);
        if (period.Status != PeriodStatus.Draft) throw new BusinessException(EditionText.Get("ThisPeriodIsFinalizedAndLocked"));
        return period;
    }

    private static void Audit(CommissionDb db, string operation, string subject, string detail) =>
        db.AuditLogs.Add(new AuditEntity { At = DateTimeOffset.UtcNow, Operation = operation, Subject = subject, Detail = detail });

    private static IQueryable<VersionEntity> VersionWithRules(CommissionDb db) => db.CommissionMethodVersions
        .Include(x => x.Levels).Include(x => x.Rewards).Include(x => x.Components).ThenInclude(x => x.Levels).AsSplitQuery();

    private static MethodRules Rules(VersionEntity version) => new(version.Levels.OrderBy(x => x.Position).Select(x =>
        new CommissionRule(x.Name, FinancialLimits.DecodeRate(x.SalesMultiplier), FinancialLimits.DecodeRate(x.CommissionMultiplier),
            FinancialLimits.DecodeRate(x.SupervisorMultiplier))).ToArray(), RewardRules(version, RewardKind.Retail),
        RewardRules(version, RewardKind.Wholesale));

    private static RewardRule[] RewardRules(VersionEntity version, RewardKind kind) => version.Rewards.Where(x => x.Kind == kind)
        .OrderBy(x => x.Position).Select(x => new RewardRule(x.Name, x.MinimumCount, FinancialLimits.DecodeRate(x.Multiplier))).ToArray();

    private static IEnumerable<RewardEntity> ToRewards(IReadOnlyList<RewardRule> rules, RewardKind kind) => rules.Select((level, i) =>
        new RewardEntity { Kind = kind, Position = i, Name = level.Name, MinimumCount = level.MinimumCount,
            Multiplier = FinancialLimits.EncodeRate(level.Multiplier) });

    private static SellerDetails ToSeller(SellerEntity x) => new(x.Id, x.Name, x.Alias, x.Code, x.Customers, x.Status, x.Settings.MethodId,
        new StandardValues(x.Settings.SalesTarget, FinancialLimits.DecodeRate(x.Settings.Rate), x.Settings.RetailReward, x.Settings.WholesaleReward))
    {
        ComponentDefaults = x.Settings.ComponentDefaults.Count == 0 ? null : x.Settings.ComponentDefaults.Select(ToStandard).ToArray()
    };

    private static PeriodDetails ToPeriod(PeriodEntity x) => new(x.Id, x.Year, x.Month, x.Campaign, x.Start, x.End, x.Notes,
#if INTERNATIONAL_EDITION
        x.Status, x.Revision, x.PreviousPeriodId, x.FinalizedAt) { Currency = Currency(x.CurrencyJson) };

    private static CurrencyDefinition Currency(string? json)
    {
        if (json is null) return CurrencyDefinition.Legacy;
        var value = JsonSerializer.Deserialize<CurrencyDefinition>(json)
            ?? throw new InvalidDataException("The recorded currency definition is invalid.");
        value.Validate();
        return value;
    }

    private static string EncodeCurrency(CurrencyDefinition currency)
    {
        currency.Validate();
        return JsonSerializer.Serialize(currency);
    }
#else
        x.Status, x.Revision, x.PreviousPeriodId, x.FinalizedAt);
#endif

    private static Participant ToParticipant(PerformanceEntity x) => new(x.Id, x.PeriodId, x.SellerId, x.Name, x.Alias, x.Code, x.Customers,
        x.MethodVersionId, x.Version.Name, x.Version.Number, new StandardValues(x.SalesTarget, FinancialLimits.DecodeRate(x.Rate),
            x.RetailReward, x.WholesaleReward), new PerformanceInput(x.Sales, x.PeriodCustomers, x.Invoices, x.RetailCount, x.WholesaleCount));
}
