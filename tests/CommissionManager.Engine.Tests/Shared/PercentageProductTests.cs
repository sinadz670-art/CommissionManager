using CommissionManager.Domain;
using CommissionManager.Engine;
using Xunit;

namespace CommissionManager.Engine.Tests;

public sealed class PercentageProductTests
{
    [Theory]
    [InlineData(0, 0, null)]
    [InlineData(4, 0, null)]
    [InlineData(5, 51, "Low")]
    [InlineData(6, 51, "Low")]
    [InlineData(9, 51, "Low")]
    [InlineData(10, 127, "High")]
    [InlineData(999, 127, "High")]
    public void QuantitySelectsTierWithoutMultiplyingAgain(int quantity, int expected, string? tier)
    {
        var engine = new CommissionEngine(new("approved", CurrencyUnit.Rial, BelowThreshold.Zero,
            PayableRounding.AwayFromZero, 1, StandardRateSupervisorRule.Version, "75 percent"), new StandardRateSupervisorRule());
        var product = MethodComponent.CreateForConfiguration(ComponentType.ProductSales);
        product = product with { DefaultStandard = new(product.Id, Reward: 101),
            Recruitment = [new("High", 10, 125.5m), new("Low", 5, 50m)] };
        var result = Assert.Single(engine.CalculateComponents([new(product, product.DefaultStandard, new(product.Id, Quantity: quantity))]));
        Assert.Equal(expected, result.Amount);
        Assert.Equal(tier, result.AchievedLevel);
        Assert.Equal(0m, result.SupervisorRate);
        Assert.Equal(0m, result.SupervisorAmount);
    }
}
