using CommissionManager.Domain;

namespace CommissionManager.Engine;

#if INTERNATIONAL_EDITION
public enum CurrencyUnit { Unspecified, Rial, Toman, International }
#else
public enum CurrencyUnit { Unspecified, Rial, Toman }
#endif
public enum BelowThreshold { Unspecified, Zero, LowestLevel }
public enum PayableRounding { Unspecified, ToEven, AwayFromZero, Down, Up }

public sealed record FinancialPolicy(string ApprovalReference, CurrencyUnit Currency, BelowThreshold BelowThreshold,
    PayableRounding Rounding, long RoundingIncrement, string SupervisorRuleId, string ThresholdDecision)
{
    public static FinancialPolicy Pending { get; } = new("", CurrencyUnit.Unspecified, BelowThreshold.Unspecified,
        PayableRounding.Unspecified, 0, "", "");

#if INTERNATIONAL_EDITION
    public string CurrencyLabel => Currency switch { CurrencyUnit.Rial => "Iranian Rial", CurrencyUnit.Toman => "Iranian Toman", CurrencyUnit.International => "Assigned currency", _ => "Currency unspecified" };
#else
    public string CurrencyLabel => Currency switch { CurrencyUnit.Rial => "ریال", CurrencyUnit.Toman => "تومان", _ => "واحد تأییدنشده" };
#endif

    public bool CanFinalize(ISupervisorRule? rule) =>
        !string.IsNullOrWhiteSpace(ApprovalReference) && !string.IsNullOrWhiteSpace(ThresholdDecision)
#if INTERNATIONAL_EDITION
        && Currency is CurrencyUnit.Rial or CurrencyUnit.Toman or CurrencyUnit.International
#else
        && Currency is CurrencyUnit.Rial or CurrencyUnit.Toman
#endif
        && BelowThreshold is BelowThreshold.Zero or BelowThreshold.LowestLevel
        && Rounding is PayableRounding.ToEven or PayableRounding.AwayFromZero or PayableRounding.Down or PayableRounding.Up
        && RoundingIncrement is > 0 and <= FinancialLimits.MaxInput
        && rule is not null && rule.Id == SupervisorRuleId;

    internal decimal Payable(decimal amount)
    {
        if (Rounding == PayableRounding.Unspecified || RoundingIncrement <= 0)
            return amount;

        decimal units = amount / RoundingIncrement;
        decimal rounded = Rounding switch
        {
            PayableRounding.ToEven => Math.Round(units, MidpointRounding.ToEven),
            PayableRounding.AwayFromZero => Math.Round(units, MidpointRounding.AwayFromZero),
            PayableRounding.Down => Math.Floor(units),
            PayableRounding.Up => Math.Ceiling(units),
            _ => throw new InvalidOperationException()
        };
        return rounded * RoundingIncrement;
    }
}

public interface ISupervisorRule
{
    string Id { get; }
    decimal Calculate(StandardValues standard, PerformanceInput input, CommissionBand? achieved);
}
