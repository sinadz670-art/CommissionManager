using CommissionManager.Domain;
using CommissionManager.Engine;
using Xunit;

namespace CommissionManager.Engine.Tests;

public sealed class ComponentEngineTests
{
    private static readonly CommissionEngine Engine = new(
        new("synthetic", CurrencyUnit.Rial, BelowThreshold.Zero, PayableRounding.AwayFromZero, 1,
            StandardRateSupervisorRule.Version, "Exact configured thresholds"), new StandardRateSupervisorRule());

    [Theory]
    [InlineData(0, 0, null)]
    [InlineData(4, 0, null)]
    [InlineData(5, 50_000_000, "Low")]
    [InlineData(9, 50_000_000, "Low")]
    [InlineData(10, 120_000_000, "High")]
    [InlineData(100, 120_000_000, "High")]
    [InlineData(int.MaxValue, 120_000_000, "High")]
    public void ProductUsesOneNonCumulativeFixedRialTier(int quantity, long expected, string? level)
    {
        var rule = MethodComponent.Create(ComponentType.ProductSales) with
        {
            Products = [new("High", 10, 120_000_000), new("Low", 5, 50_000_000)]
        };
        var output = Assert.Single(Engine.CalculateComponents([new(rule, null, new(rule.Id, Quantity: quantity))]));
        Assert.Equal(expected, output.Amount);
        Assert.Equal(level, output.AchievedLevel);
        Assert.Equal(9, output.ProductBands![0].MaximumInclusive);
        Assert.Null(output.ProductBands[1].MaximumInclusive);
        Assert.Null(output.SupervisorAmount);
        Assert.Null(output.SupervisorRate);
    }

    [Fact]
    public void ZeroThresholdAndLargeRialAmountsRemainExact()
    {
        var large = MethodComponent.Create(ComponentType.ProductSales) with { Products = [new("All", 0, FinancialLimits.MaxInput)] };
        var result = Assert.Single(Engine.CalculateComponents([new(large, null, new(large.Id))]));
        Assert.Equal(FinancialLimits.MaxInput, result.Amount);
        Assert.Equal("All", result.AchievedLevel);
    }

    [Fact]
    public void IndependentRepeatedSalesComponentsCalculateAndRoundTheirOwnSupervisor()
    {
        var first = MethodComponent.Create(ComponentType.PeriodCommission, "First") with
        { Commission = [new("Standard Tier", 100, 100, 30), new("High", 150, 120, 40)] };
        var second = MethodComponent.Create(ComponentType.PeriodCommission, "Second") with
        { Commission = [new("Standard Tier", 100, 100, 100)] };
        var output = Engine.CalculateComponents([
            new(first, new(first.Id, 101, 1), new(first.Id, Sales: 151)),
            new(second, new(second.Id, 100, 1), new(second.Id, Sales: 150))
        ]);
        Assert.Equal(new decimal?[] { 2, 2 }, output.Select(x => x.Amount));
        Assert.Equal(new decimal?[] { 0, 2 }, output.Select(x => x.SupervisorAmount));
        Assert.Equal(151.5m, output[0].CommissionBands![0].UpperExclusive);
        Assert.Equal("Standard Tier", output[0].AchievedLevel);
        Assert.Equal(.3m, output[0].SupervisorRate);
        Assert.Equal(1m, output[1].SupervisorRate);
    }

    [Fact]
    public void InvalidProductTiersAndInputsAreRejected()
    {
        var rule = MethodComponent.Create(ComponentType.ProductSales) with { Products = [new("One", 1, 3)] };
        Assert.Throws<BusinessException>(() => ComponentValidation.Rules([rule, rule]));
        Assert.Throws<BusinessException>(() => ComponentValidation.Rules([rule with { Products = [] }]));
        Assert.Throws<BusinessException>(() => ComponentValidation.Rules([rule with { Products = [new("One", 1, 2), new("Two", 1, 3)] }]));
        Assert.Throws<BusinessException>(() => ComponentValidation.Rules([rule with { Products = [new("One", -1, 2)] }]));
        Assert.Throws<BusinessException>(() => ComponentValidation.Rules([rule with { Products = [new("One", 1, -2)] }]));
        Assert.Throws<BusinessException>(() => Engine.CalculateComponents([new(rule, null, new(rule.Id, Quantity: -1))]));
        Assert.Throws<BusinessException>(() => Engine.CalculateComponents([new(rule, new(rule.Id, Reward: 1), new(rule.Id))]));
        Assert.Throws<BusinessException>(() => Engine.CalculateComponents([new(rule, null, new(rule.Id, Sales: 1))]));
    }

    [Fact]
    public void AnEmptyMethodHasNoComponents()
        => Assert.Empty(Engine.CalculateComponents([]));
}
