using CommissionManager.Domain;

namespace CommissionManager.Engine;

public sealed record ProductBand(string Name, int Minimum, int? MaximumInclusive, long Reward, bool Achieved);

public sealed record ComponentResult(AssignedComponent Assignment, decimal? Amount, string? AchievedLevel,
    IReadOnlyList<CommissionBand>? CommissionBands = null, decimal? EffectiveRate = null,
    decimal? SupervisorRate = null, decimal? SupervisorAmount = null,
    RewardBreakdown? Recruitment = null, IReadOnlyList<ProductBand>? ProductBands = null)
{
    public ComponentType Type => Assignment.Rule.Type;
    public string Name => Assignment.Rule.DisplayName;
}

public static class ComponentValidation
{
    public static void Rules(IReadOnlyList<MethodComponent> rules)
    {
        if (rules.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != rules.Count)
            throw new BusinessException(EditionText.Get("ComponentIdentifiersMustBeUnique"));
        foreach (var component in rules)
        {
            bool valid = component.Type switch
            {
                ComponentType.PeriodCommission => component.Recruitment.Count == 0 && component.Products.Count == 0
                    && MethodRulesValidator.ValidCommission(component.Commission),
                ComponentType.RetailRecruitmentReward or ComponentType.WholesaleRecruitmentReward =>
                    component.Commission.Count == 0 && component.Products.Count == 0
                    && MethodRulesValidator.ValidRewards(component.Recruitment),
                ComponentType.ProductSales => component.Commission.Count == 0 && component.Recruitment.Count == 0
                    && component.Products.Count > 0 && MethodRulesValidator.UniqueNames(component.Products.Select(x => x.Name))
                    && component.Products.All(x => x.MinimumQuantity >= 0 && x.Reward is >= 0 and <= FinancialLimits.MaxInput)
                    && component.Products.Select(x => x.MinimumQuantity).Distinct().Count() == component.Products.Count,
                _ => false
            };
            if (!valid || string.IsNullOrWhiteSpace(component.Id) || component.Id.Length > 64
                || component.DisplayName.Trim().Length is < 1 or > 120)
                throw new BusinessException($"{EditionText.Get("Check")}{component.DisplayName}{EditionText.Get("ForAValidNameUniqueTiersAndCompleteValues")}");
        }
    }

    public static void Standard(MethodComponent rule, ComponentStandard? standard)
    {
        bool valid = rule.Type switch
        {
            ComponentType.PeriodCommission => standard?.SalesTarget is >= 1 and <= FinancialLimits.MaxInput
                && standard.Rate is decimal rate && rate <= 100 && MethodRulesValidator.Rate(rate)
                && standard.Reward is null,
            ComponentType.RetailRecruitmentReward or ComponentType.WholesaleRecruitmentReward =>
                standard?.Reward is >= 0 and <= FinancialLimits.MaxInput && standard.SalesTarget is null && standard.Rate is null,
            ComponentType.ProductSales => standard is null,
            _ => false
        };
        if (!valid || (standard is not null && standard.ComponentId != rule.Id))
            throw new BusinessException($"{EditionText.Get("TheStandardValuesFor")}{rule.DisplayName}{EditionText.Get("AreIncompleteOrInvalid")}");
    }

    public static void Input(MethodComponent rule, ComponentInput input)
    {
        if (input.ComponentId != rule.Id || input.Sales is < 0 or > FinancialLimits.MaxInput || input.Quantity < 0
            || (rule.Type == ComponentType.PeriodCommission ? input.Quantity != 0 : input.Sales != 0))
            throw new BusinessException($"{EditionText.Get("EnterValidPerformanceFor")}{rule.DisplayName}{EditionText.Get("LocalizedText")}");
    }
}

public sealed partial class CommissionEngine
{
    public const string ComponentVersion = "1.2.0";

    public IReadOnlyList<ComponentResult> CalculateComponents(IReadOnlyList<AssignedComponent> assignments)
    {
        ComponentValidation.Rules(assignments.Select(x => x.Rule).ToArray());
        return assignments.Select(component =>
        {
            ComponentValidation.Standard(component.Rule, component.Standard);
            ComponentValidation.Input(component.Rule, component.Actual);
            return component.Rule.Type switch
            {
                ComponentType.PeriodCommission => SalesComponent(component),
                ComponentType.RetailRecruitmentReward or ComponentType.WholesaleRecruitmentReward => RecruitmentComponent(component),
                ComponentType.ProductSales => ProductsComponent(component),
                _ => throw new InvalidOperationException()
            };
        }).ToArray();
    }

    private ComponentResult SalesComponent(AssignedComponent component)
    {
        var standard = new StandardValues(component.Standard!.SalesTarget!.Value, component.Standard.Rate!.Value, 0, 0);
        var values = Period(component.Rule.Commission, standard, new PerformanceInput(component.Actual.Sales, 0, 0, 0, 0));
        return new(component, values.Amount, values.Level, values.Bands, values.Rate, values.SupervisorRate, values.Supervisor);
    }

    private ComponentResult RecruitmentComponent(AssignedComponent component)
    {
        var result = Reward(component.Rule.Recruitment, component.Standard!.Reward!.Value, component.Actual.Quantity);
        return new(component, result.Amount, result.Levels.SingleOrDefault(x => x.Achieved)?.Name, Recruitment: result);
    }

    private static ComponentResult ProductsComponent(AssignedComponent component)
    {
        var levels = component.Rule.Products.OrderBy(x => x.MinimumQuantity).ToArray();
        var achieved = Array.FindLastIndex(levels, x => x.MinimumQuantity <= component.Actual.Quantity);
        var bands = levels.Select((level, i) => new ProductBand(level.Name, level.MinimumQuantity,
            i == levels.Length - 1 ? null : levels[i + 1].MinimumQuantity - 1, level.Reward, i == achieved)).ToArray();
        return new(component, achieved < 0 ? 0 : levels[achieved].Reward, achieved < 0 ? null : levels[achieved].Name,
            ProductBands: bands);
    }
}
