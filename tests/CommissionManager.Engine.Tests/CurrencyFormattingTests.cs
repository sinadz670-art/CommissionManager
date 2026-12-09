using CommissionManager.Domain;
using Xunit;

namespace CommissionManager.Engine.Tests;

public sealed class CurrencyFormattingTests
{
    [Theory]
    [InlineData("USD", 1250075, "$12,500.75")]
    [InlineData("EUR", 1250075, "€12,500.75")]
    [InlineData("GBP", 1250075, "£12,500.75")]
    [InlineData("JPY", 12501, "¥12,501")]
    [InlineData("KWD", 12500750, "KWD 12,500.750")]
    public void OfflineCatalogFormatsApprovedExamples(string code, long minor, string formatted) =>
        Assert.Equal(formatted, CurrencyCatalog.All.Single(x => x.Code == code).Format(minor));

    [Theory]
    [InlineData("1,234.567")]
    [InlineData("-0.25")]
    [InlineData("10,000,000,000,000.00")]
    [InlineData("2.0.0")]
    public void RejectsPrecisionOverflowAndNegativeAmounts(string bad) =>
        Assert.False(CurrencyCatalog.Suggested.TryMinor(bad, out _));

    [Fact]
    public void CatalogIsComprehensiveAndGregorianFormattingIsCultureIndependent()
    {
        Assert.True(CurrencyCatalog.All.Count >= 150);
        var day = new DateOnly(2026, 12, 9);
        Assert.Equal("2026-12-09", EditionDates.Date(day));
        Assert.True(EditionDates.TryDate("2026-12-09", out var parsed));
        Assert.Equal(day, parsed);
        Assert.False(EditionDates.TryDate("2026-02-29", out _));
        Assert.Equal("1,234,567.125", EditionDates.Number(1234567.125m));
    }
}
