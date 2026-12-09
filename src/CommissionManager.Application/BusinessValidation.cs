using System.Text;
using CommissionManager.Domain;
using FluentValidation;

namespace CommissionManager.Application;

public sealed class SellerValidator : AbstractValidator<SellerDetails>
{
    public SellerValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160).WithMessage(EditionText.Get("EnterASellerName"));
        RuleFor(x => x.Alias).MaximumLength(160).WithMessage(EditionText.Get("TheAliasIsTooLong"));
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64).WithMessage(EditionText.Get("EnterASellerCode"));
        RuleFor(x => x.Customers).GreaterThanOrEqualTo(0).WithMessage(EditionText.Get("EnterAValidCustomerCount"));
        RuleFor(x => x.MethodId).GreaterThan(0).WithMessage(EditionText.Get("SelectACommissionMethod"));
        RuleFor(x => x.Status).IsInEnum().WithMessage(EditionText.Get("SelectAValidSellerStatus"));
    }

    public static string Key(string code) => EditionDates.Latin(code.Trim().Normalize(NormalizationForm.FormKC))
        .Replace('ي', 'ی').Replace('ك', 'ک').ToUpperInvariant();
}

public sealed class PeriodValidator : AbstractValidator<PeriodDetails>
{
    public PeriodValidator()
    {
        RuleFor(x => x.Campaign).NotEmpty().MaximumLength(160).WithMessage(EditionText.Get("EnterACampaignName"));
        RuleFor(x => x.Notes).MaximumLength(2000).WithMessage(EditionText.Get("NotesAreTooLong"));
        RuleFor(x => x.Start).GreaterThanOrEqualTo(DateOnly.FromDateTime(new System.Globalization.PersianCalendar().MinSupportedDateTime))
            .WithMessage(EditionText.Get("EnterAValidStartDate"));
        RuleFor(x => x.End).GreaterThanOrEqualTo(x => x.Start).WithMessage(EditionText.Get("TheEndDateMustBeOnOrAfterTheStartDate"));
        RuleFor(x => x.Month).InclusiveBetween(1, 12).WithMessage(EditionText.Get("EnterAValidPeriodMonth"));
        RuleFor(x => x.Year).GreaterThan(0).WithMessage(EditionText.Get("EnterAValidPeriodYear"));
    }
}
