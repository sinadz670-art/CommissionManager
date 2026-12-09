using CommissionManager.Domain;
using Xunit;

namespace CommissionManager.Engine.Tests;

public sealed class NumericInputTests
{
    [Theory]
    [InlineData("10000000", "10,000,000", false)]
    [InlineData("۶۵00000000", "6,500,000,000", false)]
    [InlineData("١٢٬٠٠٠٬٠٠٠٬٠٠٠", "12,000,000,000", false)]
    [InlineData("999999999999999", "999,999,999,999,999", false)]
    [InlineData("١٢٣٤٫٥٠٠٠", "1,234.5000", true)]
    [InlineData("1۵0٫", "150.", true)]
    [InlineData(".۵", ".5", true)]
    public void GroupsWhileRetainingExactDigits(string input, string expected, bool fraction)
    {
        Assert.Equal(expected, NumericInput.FormatEditing(input, fraction));
        Assert.True(NumericInput.TryParse(expected, out decimal value));
        Assert.True(NumericInput.TryParse(input, out decimal original));
        Assert.Equal(original, value);
    }

    [Theory]
    [InlineData("1,00")]
    [InlineData("1e9")]
    [InlineData("79228162514264337593543950336")]
    [InlineData("0.00000000000000000000000000001")]
    public void RejectsMalformedOrInexactNumbers(string input) =>
        Assert.False(NumericInput.TryParse(input, out _));
}
