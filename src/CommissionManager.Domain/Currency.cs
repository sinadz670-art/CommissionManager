using System.Globalization;
using System.Text.Json;

namespace CommissionManager.Domain;

public enum CurrencyPlacement { Before, After }
public enum CurrencyDisplay { Symbol, Code }

// Amounts supplied to the engine and database are always integer minor units.
// Thresholds and percentages may retain a fractional minor unit until selection.
public sealed record CurrencyDefinition(string Code, string Name, string Symbol, int Decimals,
    CurrencyPlacement Placement = CurrencyPlacement.Before, CurrencyDisplay Display = CurrencyDisplay.Symbol)
{
    public static CurrencyDefinition Legacy { get; } = new("IRR", "Iranian Rial", "IRR", 0);
    public const string RoundingPolicy = "AwayFromZeroPerPayable";
    public string Rounding { get; init; } = RoundingPolicy;
    public string Label => $"{Code} — {Name}";
    public long Scale => Decimals switch { 0 => 1, 1 => 10, 2 => 100, 3 => 1_000, 4 => 10_000, 5 => 100_000, 6 => 1_000_000,
        _ => throw new ArgumentOutOfRangeException(nameof(Decimals)) };

    public void Validate()
    {
        if (Code is null || Code.Length is < 3 or > 8 || Code.Any(c => c is < 'A' or > 'Z') ||
            string.IsNullOrWhiteSpace(Name) || Name.Length > 80 || Name.Any(char.IsControl) ||
            string.IsNullOrWhiteSpace(Symbol) || Symbol.Length > 12 || Symbol.Any(char.IsControl) ||
            Decimals is < 0 or > 6 || Rounding != RoundingPolicy || !Enum.IsDefined(Placement) || !Enum.IsDefined(Display))
            throw new BusinessException("Enter a 3–8 letter currency code, a name, a symbol and between 0 and 6 decimal places.");
    }

    public bool CompatibleWith(CurrencyDefinition other) => Code == other.Code && Decimals == other.Decimals && Name == other.Name;
    public decimal Major(decimal minor) => minor / Scale;

    public bool TryMinor(string input, out long minor)
    {
        minor = 0;
        if (!NumericInput.TryParse(input, out decimal major) || major < 0 || major > (decimal)FinancialLimits.MaxInput / Scale) return false;
        decimal scaled = major * Scale;
        if (decimal.Truncate(scaled) != scaled) return false;
        minor = decimal.ToInt64(scaled);
        return true;
    }

    public string Number(decimal minor) => Major(minor).ToString($"N{Decimals}", CultureInfo.InvariantCulture);

    public string Format(decimal minor, bool explicitCode = false)
    {
        string value = Number(minor);
        if (explicitCode) return Code + " " + value;
        string marker = Display == CurrencyDisplay.Code ? Code : Symbol;
        string spacing = Display == CurrencyDisplay.Code || marker == Code || char.IsLetter(marker[0]) ? " " : "";
        return Placement == CurrencyPlacement.After ? value + " " + marker : marker + spacing + value;
    }
}

public static class CurrencyCatalog
{
    private static readonly Lazy<IReadOnlyList<CurrencyDefinition>> catalog = new(Load);
    public static IReadOnlyList<CurrencyDefinition> All => catalog.Value;
    public static CurrencyDefinition Suggested => All.Single(c => c.Code == "USD");

    private static IReadOnlyList<CurrencyDefinition> Load()
    {
        using var stream = typeof(CurrencyCatalog).Assembly.GetManifestResourceStream("CommissionManager.Domain.Currencies.json")
            ?? throw new InvalidOperationException("The offline currency catalog is missing.");
        var result = JsonSerializer.Deserialize<CurrencyDefinition[]>(stream) ?? throw new InvalidDataException("The currency catalog is empty.");
        foreach (var currency in result) currency.Validate();
        return Array.AsReadOnly(result);
    }
}
