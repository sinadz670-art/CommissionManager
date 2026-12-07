using System.Text;
using CommissionManager.Domain;
using FluentValidation;

namespace CommissionManager.Application;

public sealed class SellerValidator : AbstractValidator<SellerDetails>
{
    public SellerValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160).WithMessage("نام فروشنده را وارد کنید.");
        RuleFor(x => x.Alias).MaximumLength(160).WithMessage("نام شغلی بیش از حد طولانی است.");
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64).WithMessage("کد فروشنده را وارد کنید.");
        RuleFor(x => x.Customers).GreaterThanOrEqualTo(0).WithMessage("تعداد مشتریان معتبر نیست.");
        RuleFor(x => x.MethodId).GreaterThan(0).WithMessage("روش پورسانت را انتخاب کنید.");
        RuleFor(x => x.Status).IsInEnum().WithMessage("وضعیت فروشنده معتبر نیست.");
    }

    public static string Key(string code) => PersianDates.Latin(code.Trim().Normalize(NormalizationForm.FormKC))
        .Replace('ي', 'ی').Replace('ك', 'ک').ToUpperInvariant();
}

public sealed class PeriodValidator : AbstractValidator<PeriodDetails>
{
    public PeriodValidator()
    {
        RuleFor(x => x.Campaign).NotEmpty().MaximumLength(160).WithMessage("نام طرح را وارد کنید.");
        RuleFor(x => x.Notes).MaximumLength(2000).WithMessage("توضیحات بیش از حد طولانی است.");
        RuleFor(x => x.Start).GreaterThanOrEqualTo(DateOnly.FromDateTime(new System.Globalization.PersianCalendar().MinSupportedDateTime))
            .WithMessage("تاریخ شروع معتبر نیست.");
        RuleFor(x => x.End).GreaterThanOrEqualTo(x => x.Start).WithMessage("تاریخ پایان باید پس از شروع یا همان روز باشد.");
        RuleFor(x => x.Month).InclusiveBetween(1, 12).WithMessage("ماه دوره معتبر نیست.");
        RuleFor(x => x.Year).GreaterThan(0).WithMessage("سال دوره معتبر نیست.");
    }
}
