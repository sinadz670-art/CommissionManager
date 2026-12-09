using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Engine;
using Microsoft.EntityFrameworkCore;

namespace CommissionManager.Infrastructure;

public sealed partial class CommissionStore
{
    private static MethodComponent ToComponent(ComponentEntity entity)
    {
        var levels = entity.Levels.OrderBy(x => x.Position).ToArray();
        return entity.Type switch
        {
            ComponentType.PeriodCommission => new(entity.ComponentId, entity.Type, entity.DisplayName,
                levels.Select(x => new CommissionRule(x.Name, FinancialLimits.DecodeRate(x.Threshold),
                    FinancialLimits.DecodeRate(x.Value), FinancialLimits.DecodeRate(x.Supervisor))).ToArray(), [], []),
            ComponentType.ProductSales => new(entity.ComponentId, entity.Type, entity.DisplayName, [], [],
                levels.Select(x => new ProductLevel(x.Name, checked((int)x.Threshold), x.Value)).ToArray()),
            _ => new(entity.ComponentId, entity.Type, entity.DisplayName, [],
                levels.Select(x => new RewardRule(x.Name, checked((int)x.Threshold), FinancialLimits.DecodeRate(x.Value))).ToArray(), [])
        };
    }

    private static ComponentEntity ToEntity(MethodComponent rule, int position) => new()
    {
        ComponentId = rule.Id, DisplayName = rule.DisplayName, Type = rule.Type, Position = position,
        Levels = rule.Type switch
        {
            ComponentType.PeriodCommission => rule.Commission.Select((x, i) => new ComponentLevelEntity
            {
                Position = i, Name = x.Name, Threshold = FinancialLimits.EncodeRate(x.SalesMultiplier),
                Value = FinancialLimits.EncodeRate(x.CommissionMultiplier), Supervisor = FinancialLimits.EncodeRate(x.SupervisorMultiplier)
            }).ToList(),
            ComponentType.ProductSales => rule.Products.Select((x, i) => new ComponentLevelEntity
            { Position = i, Name = x.Name, Threshold = x.MinimumQuantity, Value = x.Reward }).ToList(),
            _ => rule.Recruitment.Select((x, i) => new ComponentLevelEntity
            { Position = i, Name = x.Name, Threshold = x.MinimumCount, Value = FinancialLimits.EncodeRate(x.Multiplier) }).ToList()
        }
    };

    private static MethodComponent Normalize(MethodComponent rule) => rule with
    {
        DisplayName = rule.DisplayName.Trim(),
        Commission = rule.Commission.Select(x => x with { Name = x.Name.Trim() }).ToArray(),
        Recruitment = rule.Recruitment.Select(x => x with { Name = x.Name.Trim() }).ToArray(),
        Products = rule.Products.Select(x => x with { Name = x.Name.Trim() }).ToArray()
    };

    private static IReadOnlyList<MethodComponent> Components(VersionEntity version) =>
        version.Components.OrderBy(x => x.Position).Select(ToComponent).ToArray();

    private static ComponentStandard? LegacyStandard(MethodComponent rule, long methodId, long sales,
        long rate, long retail, long wholesale) =>
        rule.Id != MethodComponent.LegacyId(methodId, rule.Type) ? null : rule.Type switch
        {
            ComponentType.PeriodCommission => new(rule.Id, sales, FinancialLimits.DecodeRate(rate)),
            ComponentType.RetailRecruitmentReward => new(rule.Id, Reward: retail),
            ComponentType.WholesaleRecruitmentReward => new(rule.Id, Reward: wholesale),
            _ => null
        };

    private static ComponentStandard ToStandard(ComponentDefaultEntity row) =>
        new(row.ComponentId, row.Target, row.Rate is long rate ? FinancialLimits.DecodeRate(rate) : null, row.Reward);

    private static List<PerformanceComponentEntity> CaptureComponents(VersionEntity version, SettingsEntity settings)
    {
        var defaults = settings.ComponentDefaults.ToDictionary(x => x.ComponentId, ToStandard, StringComparer.Ordinal);
        return Components(version).Select(rule =>
        {
            ComponentStandard? standard = defaults.GetValueOrDefault(rule.Id)
                ?? LegacyStandard(rule, settings.MethodId, settings.SalesTarget, settings.Rate, settings.RetailReward, settings.WholesaleReward);
            ComponentValidation.Standard(rule, standard);
            return new PerformanceComponentEntity
            {
                ComponentId = rule.Id, VersionId = version.Id, Target = standard?.SalesTarget,
                Rate = standard?.Rate is decimal rate ? FinancialLimits.EncodeRate(rate) : null, Reward = standard?.Reward
            };
        }).ToList();
    }

    private static IReadOnlyList<AssignedComponent> Assigned(PerformanceEntity row, VersionEntity version,
        IReadOnlyDictionary<string, string> names)
    {
        var assigned = row.Components.ToDictionary(x => x.ComponentId, StringComparer.Ordinal);
        return Components(version).Select(rule =>
        {
            if (names.TryGetValue(rule.Id, out var name)) rule = rule with { DisplayName = name };
            if (version.Dynamic)
            {
                if (!assigned.TryGetValue(rule.Id, out var input))
                    throw new BusinessException(EditionText.Get("AStoredPeriodComponentIsIncomplete"));
                var standard = rule.Type == ComponentType.ProductSales ? null : new ComponentStandard(rule.Id,
                    input.Target, input.Rate is long rate ? FinancialLimits.DecodeRate(rate) : null, input.Reward);
                return new AssignedComponent(rule, standard, new ComponentInput(rule.Id, input.Sales, input.Quantity));
            }

            int count = rule.Type switch
            {
                ComponentType.RetailRecruitmentReward => row.RetailCount,
                ComponentType.WholesaleRecruitmentReward => row.WholesaleCount,
                _ => 0
            };
            return new AssignedComponent(rule, LegacyStandard(rule, version.MethodId, row.SalesTarget, row.Rate,
                row.RetailReward, row.WholesaleReward),
                new ComponentInput(rule.Id, rule.Type == ComponentType.PeriodCommission ? row.Sales : 0, count));
        }).ToArray();
    }

    private static Task<Dictionary<string, string>> Names(CommissionDb db, long periodId) => db.Set<PeriodComponentNameEntity>()
        .Where(x => x.PeriodId == periodId).ToDictionaryAsync(x => x.ComponentId, x => x.DisplayName);

    public Task<IReadOnlyList<AssignedComponent>> ParticipationComponents(long periodId, long participantId) =>
        Read<IReadOnlyList<AssignedComponent>>(async db =>
        {
            var row = await ComponentPerformance(db, periodId, participantId);
            var version = await VersionWithRules(db).SingleAsync(x => x.Id == row.MethodVersionId);
            return Assigned(row, version, await Names(db, periodId));
        });

    private static async Task<PerformanceEntity> ComponentPerformance(CommissionDb db, long periodId, long participantId) =>
        await db.SellerPerformances.Include(x => x.Components).SingleOrDefaultAsync(x => x.PeriodId == periodId && x.Id == participantId)
            ?? throw new BusinessException(EditionText.Get("TheSellerPerformanceRecordWasNotFound"));

    public Task SaveComponentPerformance(long periodId, long participantId, int customers, int invoices, IReadOnlyList<ComponentInput> components) =>
        Write(async db =>
        {
            await Draft(db, periodId);
            var row = await ComponentPerformance(db, periodId, participantId);
            var version = await VersionWithRules(db).SingleAsync(x => x.Id == row.MethodVersionId);
            var rules = Components(version);
            Validation.Require(new PerformanceValidator(), new PerformanceInput(0, customers, invoices, 0, 0));
            if (components.Count != rules.Count || components.Select(x => x.ComponentId).Distinct(StringComparer.Ordinal).Count() != rules.Count)
                throw new BusinessException(EditionText.Get("PerformanceComponentsDoNotMatchTheAssignedMethod"));
            var inputs = components.ToDictionary(x => x.ComponentId, StringComparer.Ordinal);
            foreach (var rule in rules)
            {
                if (!inputs.TryGetValue(rule.Id, out var input))
                    throw new BusinessException(EditionText.Get("ThePerformanceComponentIsNotPartOfTheAssignedMethod"));
                ComponentValidation.Input(rule, input);
                if (version.Dynamic)
                {
                    var saved = row.Components.Single(x => x.ComponentId == rule.Id);
                    saved.Sales = input.Sales;
                    saved.Quantity = input.Quantity;
                }
                else if (rule.Type == ComponentType.PeriodCommission) row.Sales = input.Sales;
                else if (rule.Type == ComponentType.RetailRecruitmentReward) row.RetailCount = input.Quantity;
                else if (rule.Type == ComponentType.WholesaleRecruitmentReward) row.WholesaleCount = input.Quantity;
            }
            row.PeriodCustomers = customers;
            row.Invoices = invoices;
            Audit(db, EditionText.Get("SavedComponentPerformance"), $"{EditionText.Get("Period_522fc87c")}{periodId}", row.Code);
        });

    public Task RenamePeriodComponent(long periodId, string componentId, string displayName) => Write(async db =>
    {
        await Draft(db, periodId);
        displayName = displayName.Trim();
        if (displayName.Length is < 1 or > 120)
            throw new BusinessException(EditionText.Get("ComponentNamesMustBeBetween1And120Characters"));
        if (!await db.Set<ComponentEntity>().AnyAsync(c => c.ComponentId == componentId
            && db.SellerPerformances.Any(p => p.PeriodId == periodId && p.MethodVersionId == c.VersionId)))
            throw new BusinessException(EditionText.Get("TheComponentIsNotPartOfTheAssignedMethod"));
        var names = db.Set<PeriodComponentNameEntity>();
        var entry = await names.FindAsync(periodId, componentId);
        if (entry is null)
            names.Add(new PeriodComponentNameEntity { PeriodId = periodId, ComponentId = componentId, DisplayName = displayName });
        else entry.DisplayName = displayName;
        Audit(db, EditionText.Get("PeriodComponentDisplayName"), $"{EditionText.Get("Period_522fc87c")}{periodId}", displayName);
    });
}
