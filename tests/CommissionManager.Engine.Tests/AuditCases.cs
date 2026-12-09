using CommissionManager.Domain;
using CommissionManager.Engine;
using Xunit;

namespace CommissionManager.Engine.Tests;

public sealed class AuditCases
{
    // Whole-Rial expectations independently tabulated from the approved percentages.
    [Theory]
    [InlineData(0,0,0,0,0,0,0)]
    [InlineData(1,1,1,0,0,0,0)]
    [InlineData(749,2,3,0,101,102,0)]
    [InlineData(750,2,3,4,101,102,2)]
    [InlineData(751,3,4,4,101,102,2)]
    [InlineData(799,4,5,4,253,152,2)]
    [InlineData(850,4,5,4,253,152,2)]
    [InlineData(899,4,5,4,253,152,2)]
    [InlineData(900,4,5,5,253,152,2)]
    [InlineData(949,4,5,5,253,152,2)]
    [InlineData(999,4,5,5,253,152,2)]
    [InlineData(1000,4,5,10,253,152,3)]
    [InlineData(1001,4,5,10,253,152,3)]
    [InlineData(1050,4,5,11,253,152,3)]
    [InlineData(1150,4,5,12,253,152,3)]
    [InlineData(1199,4,5,12,253,152,4)]
    [InlineData(1200,4,5,18,253,152,5)]
    [InlineData(1201,4,5,18,253,152,5)]
    [InlineData(1250,0,5,19,0,152,5)]
    [InlineData(1500,4,0,23,253,0,6)]
    [InlineData(999999999999999L,4,5,15000000000000L,253,152,4000000000000L)]
    public void MatchesIndependentWorksheet(long sales, int retail, int wholesale, long commission, long retailPay, long wholesalePay, long supervisor)
    {
        var policy = new FinancialPolicy("Audit", CurrencyUnit.Rial, BelowThreshold.Zero, PayableRounding.AwayFromZero, 1,
            StandardRateSupervisorRule.Version, "Approved threshold formula");
        var engine = new CommissionEngine(policy, new StandardRateSupervisorRule());
        var rule = new MethodRules(
            [new("پایه", 75, 50, 20), new("Standard Tier", 100, 100, 30), new("برتر", 120, 150, 40)],
            [new("Standard Tier", 2, 100), new("برتر", 4, 250)], [new("Standard Tier", 3, 100), new("برتر", 5, 149.5m)]);
        var result = engine.Calculate(rule, new(1000, 1, 101, 102), new(sales, 0, 0, retail, wholesale));
        Assert.Equal((decimal)commission, result.Commission);
        Assert.Equal((decimal)retailPay, result.Retail.Amount);
        Assert.Equal((decimal)wholesalePay, result.Wholesale.Amount);
        Assert.Equal((decimal)supervisor, result.Supervisor);
        Assert.Equal((decimal)(commission + retailPay + wholesalePay), result.Benefits);
        Assert.Equal((decimal)(commission + retailPay + wholesalePay + supervisor), result.Benefits + result.Supervisor);
    }
}
