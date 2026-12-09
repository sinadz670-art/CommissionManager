using CommissionManager.Domain;
using CommissionManager.Engine;
using Xunit;

namespace CommissionManager.Engine.Tests;

public sealed class EditionProfileTests
{
    [Fact]
    public void BuildSelectsTheExpectedCultureCalendarAndRuntimeIdentity()
    {
        var date = new DateOnly(2026, 3, 21);
#if INTERNATIONAL_EDITION
        Assert.Equal("International", EditionProfile.Name);
        Assert.Equal("CommissionManager-English", EditionProfile.LocalDataDirectory);
        Assert.Equal(@"Local\CommissionManager.English.Desktop", EditionProfile.Mutex);
        Assert.Equal("2026-03-21", EditionDates.Date(date));
        Assert.Equal((2026, 3), EditionDates.YearMonth(date));
        Assert.Equal("Dashboard", EditionText.Get("Dashboard"));
#else
        Assert.Equal("Persian", EditionProfile.Name);
        Assert.Equal("CommissionManager", EditionProfile.LocalDataDirectory);
        Assert.Equal(@"Local\CommissionManager.Desktop", EditionProfile.Mutex);
        Assert.Equal("۱۴۰۵/۰۱/۰۱", EditionDates.Date(date));
        Assert.Equal((1405, 1), EditionDates.YearMonth(date));
        Assert.Equal("داشبورد", EditionText.Get("Dashboard"));
#endif
        Assert.True(EditionDates.TryDate(EditionDates.Date(date), out var roundTrip));
        Assert.Equal(date, roundTrip);
    }

    [Theory]
    [InlineData("12,500", 12500L)]
    [InlineData("۱۲٬۵۰۰", 12500L)]
    public void SharedCountEditorParsesExactWholeValues(string text, long expected)
    {
        Assert.True(NumericInput.TryParse(text, out var actual));
        Assert.Equal((decimal)expected, actual);
    }

    [Fact]
    public void EditionBuildsProduceTheSameApprovedPaymentsInEquivalentMinorUnits()
    {
        var policy = new FinancialPolicy("Approved example", CurrencyUnit.Rial, BelowThreshold.Zero,
            PayableRounding.AwayFromZero, 1, StandardRateSupervisorRule.Version, "75 percent threshold");
        var engine = new CommissionEngine(policy, new StandardRateSupervisorRule());
        var rules = new MethodRules(
            [new("Entry", 75, 50, 20), new(FinancialLimits.Standard, 100, 100, 25), new("Target", 120, 120, 30)],
            [new(FinancialLimits.Standard, 2, 100), new("High", 4, 250)],
            [new(FinancialLimits.Standard, 1, 100), new("High", 3, 175)]);
        var result = engine.Calculate(rules, new StandardValues(1_000_000_000, 1, 1_000_000, 700_000),
            new PerformanceInput(1_200_000_000, 0, 0, 4, 3));

        Assert.Equal("Target", result.Level);
        Assert.Equal(750_000_000m, result.Bands[0].Minimum);
        Assert.Equal(14_400_000m, result.Commission);
        Assert.Equal(2_500_000m, result.Retail.Amount);
        Assert.Equal(1_225_000m, result.Wholesale.Amount);
        Assert.Equal(3_600_000m, result.Supervisor);
        Assert.Equal(18_125_000m, result.Benefits);
    }
}
