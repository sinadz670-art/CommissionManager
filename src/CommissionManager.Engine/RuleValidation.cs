using CommissionManager.Domain;
using FluentValidation;

namespace CommissionManager.Engine;

public sealed class MethodRulesValidator : AbstractValidator<MethodRules>
{
    public MethodRulesValidator()
    {
        RuleFor(x => x.Commission).Must(ValidCommission).WithMessage(
            EditionText.Get("CommissionTiersNeedUniqueNamesAndThresholdsTheStandardTierRequire"));
        RuleFor(x => x.Retail).Must(ValidRewards).WithMessage(EditionText.Get("RetailRewardTiersNeedUniqueNamesAndCountsAndAStandardTierWithA100"));
        RuleFor(x => x.Wholesale).Must(ValidRewards).WithMessage(EditionText.Get("WholesaleRewardTiersNeedUniqueNamesAndCountsAndAStandardTierWithA"));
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
        RuleFor(x => x.SalesTarget).InclusiveBetween(1, FinancialLimits.MaxInput).WithMessage(EditionText.Get("EnterAPositiveSalesTargetWithinTheAllowedRange"));
        RuleFor(x => x.Rate).Must(x => x <= 100 && MethodRulesValidator.Rate(x)).WithMessage(EditionText.Get("EnterAStandardRateBetween0And100"));
        RuleFor(x => x.RetailReward).InclusiveBetween(0, FinancialLimits.MaxInput).WithMessage(EditionText.Get("EnterAValidStandardRetailReward"));
        RuleFor(x => x.WholesaleReward).InclusiveBetween(0, FinancialLimits.MaxInput).WithMessage(EditionText.Get("EnterAValidStandardWholesaleReward"));
    }
}

public sealed class PerformanceValidator : AbstractValidator<PerformanceInput>
{
    public PerformanceValidator()
    {
        RuleFor(x => x.Sales).InclusiveBetween(0, FinancialLimits.MaxInput).WithMessage(EditionText.Get("TheSalesAmountIsOutsideTheAllowedRange"));
        RuleFor(x => x.Customers).GreaterThanOrEqualTo(0).WithMessage(EditionText.Get("EnterAValidPeriodCustomerCount"));
        RuleFor(x => x.Invoices).GreaterThanOrEqualTo(0).WithMessage(EditionText.Get("EnterAValidInvoiceCount"));
        RuleFor(x => x.RetailCount).GreaterThanOrEqualTo(0).WithMessage(EditionText.Get("EnterAValidRetailerCount"));
        RuleFor(x => x.WholesaleCount).GreaterThanOrEqualTo(0).WithMessage(EditionText.Get("EnterAValidWholesalerCount"));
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
