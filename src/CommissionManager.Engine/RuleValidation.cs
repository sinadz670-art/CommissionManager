using CommissionManager.Domain;
using FluentValidation;

namespace CommissionManager.Engine;

public sealed class MethodRulesValidator : AbstractValidator<MethodRules>
{
    public MethodRulesValidator()
    {
        RuleFor(x => x.Commission).Must(ValidCommission).WithMessage(
            "Commission tiers need unique names and thresholds. The Standard Tier requires 100% target and commission multipliers.");
        RuleFor(x => x.Retail).Must(ValidRewards).WithMessage("Retail reward tiers need unique names and counts and a Standard Tier with a 100% multiplier.");
        RuleFor(x => x.Wholesale).Must(ValidRewards).WithMessage("Wholesale reward tiers need unique names and counts and a Standard Tier with a 100% multiplier.");
    }

    public static bool Rate(decimal n) => n >= 0 && n <= FinancialLimits.MaxPercentage && decimal.Truncate(n * FinancialLimits.RateScale) == n * FinancialLimits.RateScale;

    internal static bool UniqueNames(IEnumerable<string> names)
    {
        string[] trimmed = names.Select(x => x.Trim()).ToArray();
        return trimmed.All(x => x.Length is > 0 and <= 80) && trimmed.Distinct(StringComparer.OrdinalIgnoreCase).Count() == trimmed.Length;
    }

    internal static bool ValidCommission(IReadOnlyList<CommissionRule> rules) =>
        UniqueNames(rules.Select(x => x.Name)) && rules.Count(x => x.Name == FinancialLimits.Standard &&
            x.SalesMultiplier == 100 && x.CommissionMultiplier == 100) == 1
        && rules.Select(x => x.SalesMultiplier).Distinct().Count() == rules.Count
        && rules.All(x => Rate(x.SalesMultiplier) && Rate(x.CommissionMultiplier) && Rate(x.SupervisorMultiplier));

    internal static bool ValidRewards(IReadOnlyList<RewardRule> rules) =>
        UniqueNames(rules.Select(x => x.Name)) && rules.Count(x => x.Name == FinancialLimits.Standard && x.Multiplier == 100) == 1
        && rules.Select(x => x.MinimumCount).Distinct().Count() == rules.Count
        && rules.All(x => x.MinimumCount >= 0 && Rate(x.Multiplier));
}

public sealed class StandardValuesValidator : AbstractValidator<StandardValues>
{
    public StandardValuesValidator()
    {
        RuleFor(x => x.SalesTarget).InclusiveBetween(1, FinancialLimits.MaxInput).WithMessage("Enter a positive sales target within the allowed range.");
        RuleFor(x => x.Rate).Must(x => x <= 100 && MethodRulesValidator.Rate(x)).WithMessage("Enter a standard rate between 0% and 100%.");
        RuleFor(x => x.RetailReward).InclusiveBetween(0, FinancialLimits.MaxInput).WithMessage("Enter a valid standard retail reward.");
        RuleFor(x => x.WholesaleReward).InclusiveBetween(0, FinancialLimits.MaxInput).WithMessage("Enter a valid standard wholesale reward.");
    }
}

public sealed class PerformanceValidator : AbstractValidator<PerformanceInput>
{
    public PerformanceValidator()
    {
        RuleFor(x => x.Sales).InclusiveBetween(0, FinancialLimits.MaxInput).WithMessage("The sales amount is outside the allowed range.");
        RuleFor(x => x.Customers).GreaterThanOrEqualTo(0).WithMessage("Enter a valid period customer count.");
        RuleFor(x => x.Invoices).GreaterThanOrEqualTo(0).WithMessage("Enter a valid invoice count.");
        RuleFor(x => x.RetailCount).GreaterThanOrEqualTo(0).WithMessage("Enter a valid retailer count.");
        RuleFor(x => x.WholesaleCount).GreaterThanOrEqualTo(0).WithMessage("Enter a valid wholesaler count.");
    }
}

public static class Validation
{
    public static void Require<T>(AbstractValidator<T> validator, T input)
    {
        var result = validator.Validate(input);
        if (!result.IsValid)
            throw new BusinessException(string.Join(Environment.NewLine, result.Errors.Select(x => x.ErrorMessage)));
    }
}
