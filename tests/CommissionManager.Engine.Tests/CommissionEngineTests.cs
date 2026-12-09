using CommissionManager.Domain;
using CommissionManager.Engine;
using Xunit;

namespace CommissionManager.Engine.Tests;

public sealed class CommissionEngineTests
{
    private static readonly StandardValues Standard = new(1_000_000_000, 1, 1_000_000, 700_000);
    private static readonly MethodRules Rules = new(
        [new("پایه", 75, 50, 20), new("Standard Tier", 100, 100, 25), new("برتر", 120, 120, 30)],
        [new("Standard Tier", 2, 100), new("برتر", 4, 250)],
        [new("Standard Tier", 1, 100), new("برتر", 3, 175)]);

    private static CommissionEngine Engine() => new(new FinancialPolicy("test approved", CurrencyUnit.Rial,
        BelowThreshold.Zero, PayableRounding.AwayFromZero, 1, StandardRateSupervisorRule.Version, "75%"), new StandardRateSupervisorRule());

    [Theory]
    [InlineData(0L, null, 0L)]
    [InlineData(650_000_000L, null, 0L)]
    [InlineData(749_999_999L, null, 0L)]
    [InlineData(750_000_000L, "پایه", 3_750_000L)]
    [InlineData(750_000_001L, "پایه", 3_750_000L)]
    [InlineData(999_999_999L, "پایه", 5_000_000L)]
    [InlineData(1_000_000_000L, "Standard Tier", 10_000_000L)]
    [InlineData(1_000_000_001L, "Standard Tier", 10_000_000L)]
    [InlineData(1_199_999_999L, "Standard Tier", 12_000_000L)]
    [InlineData(1_200_000_000L, "برتر", 14_400_000L)]
    [InlineData(1_200_000_001L, "برتر", 14_400_000L)]
    [InlineData(900_000_000_000_000L, "برتر", 10_800_000_000_000L)]
    public void InclusiveLowerExclusiveUpperAndCommissionOnEntireSales(long sales, string? level, long amount)
    {
        var result = Engine().Calculate(Rules, Standard, new PerformanceInput(sales, 0, 0, 0, 0));
        Assert.Equal(level, result.Level);
        Assert.Equal((decimal)amount, result.Commission);
        Assert.Equal(750_000_000m, result.Bands[0].Minimum);
        Assert.Equal(1_000_000_000m, result.Bands[0].UpperExclusive);
        Assert.Null(result.Bands[^1].UpperExclusive);
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(1, 1, 0, 700_000)]
    [InlineData(2, 2, 1_000_000, 700_000)]
    [InlineData(3, 3, 1_000_000, 1_225_000)]
    [InlineData(4, 4, 2_500_000, 1_225_000)]
    public void IndependentRewardsBelowMinimumSales(int retail, int wholesale, int expectedRetail, int expectedWholesale)
    {
        var result = Engine().Calculate(Rules, Standard, new PerformanceInput(0, 80, 50, retail, wholesale));
        Assert.Equal(expectedRetail, result.Retail.Amount);
        Assert.Equal(expectedWholesale, result.Wholesale.Amount);
        Assert.Equal((decimal)(expectedRetail + expectedWholesale), result.Benefits);
        Assert.Equal(0m, result.Supervisor);
    }

    [Fact]
    public void SupervisorUsesStandardRateAndItsOwnMultiplier()
    {
        var result = Engine().Calculate(Rules, Standard, new PerformanceInput(12_000_000_000, 0, 0, 4, 3));
        Assert.Equal(144_000_000m, result.Commission);
        Assert.Equal(36_000_000m, result.Supervisor);
        Assert.Equal(result.Commission + result.Retail.Amount + result.Wholesale.Amount, result.Benefits);
        var noRewards = Engine().Calculate(Rules, Standard, new PerformanceInput(12_000_000_000, 0, 0, 0, 0));
        Assert.Equal(result.Supervisor, noRewards.Supervisor);
    }

    [Fact]
    public void ExactFractionalThresholdDoesNotRoundDown()
    {
        var result = Engine().Calculate(Rules, Standard with { SalesTarget = 101 }, new PerformanceInput(75, 0, 0, 0, 0));
        Assert.Equal(75.75m, result.Bands[0].Minimum);
        Assert.Null(result.Level);
        Assert.Equal("پایه", Engine().Calculate(Rules, Standard with { SalesTarget = 101 }, new PerformanceInput(76, 0, 0, 0, 0)).Level);
    }

    [Fact]
    public void RoundsPayablesIndividuallyAtMidpoint()
    {
        var rules = new MethodRules([new("Standard Tier", 100, 100, 100)], [new("پایه", 0, 50), new("Standard Tier", 2, 100)],
            [new("پایه", 0, 50), new("Standard Tier", 2, 100)]);
        var result = Engine().Calculate(rules, new StandardValues(1, 1, 1, 1), new PerformanceInput(50, 0, 0, 0, 0));
        Assert.Equal(1m, result.Commission);
        Assert.Equal(1m, result.Retail.Amount);
        Assert.Equal(1m, result.Wholesale.Amount);
        Assert.Equal(1m, result.Supervisor);
        Assert.Equal(3m, result.Benefits);
    }

    [Fact]
    public void IndependentMethodsAndSellerStandards()
    {
        var input = new PerformanceInput(1_000_000_000, 0, 0, 2, 0);
        var different = Rules with { Commission = [new("Standard Tier", 100, 100, 70)] };
        Assert.Equal(20_000_000m, Engine().Calculate(different, Standard with { Rate = 2 }, input).Commission);
        Assert.Equal(14_000_000m, Engine().Calculate(different, Standard with { Rate = 2 }, input).Supervisor);
        Assert.Equal(2_500_000m, Engine().Calculate(Rules, Standard, input).Supervisor);
    }

    [Fact]
    public void RejectsOverlappingThresholdsAndInvalidData()
    {
        var input = new PerformanceInput(25, 0, 0, 0, 0);
        var duplicate = Rules with { Commission = [.. Rules.Commission, new("تکراری", 100, 80, 30)] };
        Assert.Throws<BusinessException>(() => Engine().Calculate(duplicate, Standard, input));
        Assert.Throws<BusinessException>(() => Engine().Calculate(Rules, Standard with { SalesTarget = 0 }, input));
        Assert.Throws<BusinessException>(() => Engine().Calculate(Rules, Standard with { Rate = .00001m }, input));
        Assert.Throws<BusinessException>(() => Engine().Calculate(Rules, Standard, input with { Sales = -1 }));
        Assert.Throws<BusinessException>(() => Engine().Calculate(Rules, Standard, input with { RetailCount = -1 }));
    }

    [Fact]
    public void MissingPolicyDoesNotAppearApproved()
    {
        var pending = new CommissionEngine();
        var result = pending.Calculate(Rules, Standard, new PerformanceInput(10, 1, 1, 2, 0));
        Assert.False(pending.CanFinalize);
        Assert.Null(result.Commission);
        Assert.Null(result.Supervisor);
        Assert.Equal(1_000_000m, result.Retail.Amount);
    }
}
