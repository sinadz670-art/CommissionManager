using CommissionManager.Domain;
using FluentValidation;

namespace CommissionManager.Engine;

public sealed class MethodRulesValidator : AbstractValidator<MethodRules>
{
    public MethodRulesValidator()
    {
        RuleFor(x => x.Commission).Must(ValidCommission).WithMessage(
            "سطوح پورسانت باید نام و آستانه یکتا داشته باشند. ضرایب مبلغ و پورسانت سطح استاندارد باید ۱۰۰٪ باشند.");
        RuleFor(x => x.Retail).Must(ValidRewards).WithMessage("سطوح پاداش خرده‌فروش باید نام و تعداد یکتا و یک سطح استاندارد ۱۰۰٪ داشته باشند.");
        RuleFor(x => x.Wholesale).Must(ValidRewards).WithMessage("سطوح پاداش عمده‌فروش باید نام و تعداد یکتا و یک سطح استاندارد ۱۰۰٪ داشته باشند.");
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
        RuleFor(x => x.SalesTarget).InclusiveBetween(1, FinancialLimits.MaxInput).WithMessage("مبلغ استاندارد فروش باید مثبت و در محدوده مجاز باشد.");
        RuleFor(x => x.Rate).Must(x => x <= 100 && MethodRulesValidator.Rate(x)).WithMessage("درصد استاندارد باید بین صفر و ۱۰۰ باشد.");
        RuleFor(x => x.RetailReward).InclusiveBetween(0, FinancialLimits.MaxInput).WithMessage("مبلغ استاندارد خرده‌فروش معتبر نیست.");
        RuleFor(x => x.WholesaleReward).InclusiveBetween(0, FinancialLimits.MaxInput).WithMessage("مبلغ استاندارد عمده‌فروش معتبر نیست.");
    }
}

public sealed class PerformanceValidator : AbstractValidator<PerformanceInput>
{
    public PerformanceValidator()
    {
        RuleFor(x => x.Sales).InclusiveBetween(0, FinancialLimits.MaxInput).WithMessage("مبلغ فروش خارج از محدوده مجاز است.");
        RuleFor(x => x.Customers).GreaterThanOrEqualTo(0).WithMessage("تعداد مشتریان دوره معتبر نیست.");
        RuleFor(x => x.Invoices).GreaterThanOrEqualTo(0).WithMessage("تعداد فاکتور معتبر نیست.");
        RuleFor(x => x.RetailCount).GreaterThanOrEqualTo(0).WithMessage("تعداد خرده‌فروشان معتبر نیست.");
        RuleFor(x => x.WholesaleCount).GreaterThanOrEqualTo(0).WithMessage("تعداد عمده‌فروشان معتبر نیست.");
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
