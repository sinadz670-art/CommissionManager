using System.Text;
using CommissionManager.Domain;
using FluentValidation;

namespace CommissionManager.Application;

public sealed class SellerValidator : AbstractValidator<SellerDetails>
{
    public SellerValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160).WithMessage("Enter a seller name.");
        RuleFor(x => x.Alias).MaximumLength(160).WithMessage("The alias is too long.");
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64).WithMessage("Enter a seller code.");
        RuleFor(x => x.Customers).GreaterThanOrEqualTo(0).WithMessage("Enter a valid customer count.");
        RuleFor(x => x.MethodId).GreaterThan(0).WithMessage("Select a commission method.");
        RuleFor(x => x.Status).IsInEnum().WithMessage("Select a valid seller status.");
    }

    public static string Key(string code) => EnglishDates.Latin(code.Trim().Normalize(NormalizationForm.FormKC))
        .Replace('ي', 'ی').Replace('ك', 'ک').ToUpperInvariant();
}

public sealed class PeriodValidator : AbstractValidator<PeriodDetails>
{
    public PeriodValidator()
    {
        RuleFor(x => x.Campaign).NotEmpty().MaximumLength(160).WithMessage("Enter a campaign name.");
        RuleFor(x => x.Notes).MaximumLength(2000).WithMessage("Notes are too long.");
        RuleFor(x => x.Start).GreaterThanOrEqualTo(DateOnly.FromDateTime(new System.Globalization.PersianCalendar().MinSupportedDateTime))
            .WithMessage("Enter a valid start date.");
        RuleFor(x => x.End).GreaterThanOrEqualTo(x => x.Start).WithMessage("The end date must be on or after the start date.");
        RuleFor(x => x.Month).InclusiveBetween(1, 12).WithMessage("Enter a valid period month.");
        RuleFor(x => x.Year).GreaterThan(0).WithMessage("Enter a valid period year.");
    }
}
