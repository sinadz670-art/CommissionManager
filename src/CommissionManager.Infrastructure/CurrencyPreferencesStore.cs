using System.Text.Json;
using CommissionManager.Domain;

namespace CommissionManager.Infrastructure;

public sealed class CurrencyPreferencesStore(DatabaseLocation location)
{
    private readonly string path = Path.Combine(location.Settings, "currency.json");
    private CurrencyPreferences settings = new(null, []);
    public CurrencyDefinition? Default => settings.Default;
    public IReadOnlyList<CurrencyDefinition> Options => CurrencyCatalog.All
        .Concat(settings.Definitions.Where(x => !CurrencyCatalog.All.Any(c => c.Code == x.Code)))
        .Select(x => settings.Definitions.FirstOrDefault(c => c.Code == x.Code) ?? x)
        .OrderBy(x => x.Code, StringComparer.Ordinal).ToArray();

    public void Load()
    {
        if (!File.Exists(path)) return;
        var value = JsonSerializer.Deserialize<CurrencyPreferences>(File.ReadAllText(path))
            ?? throw new InvalidDataException("Invalid currency preferences.");
        if (value.Definitions is null || value.Definitions.Select(x => x.Code).Distinct().Count() != value.Definitions.Length)
            throw new InvalidDataException("Invalid currency definitions in preferences.");
        value.Default?.Validate();
        foreach (var currency in value.Definitions) currency.Validate();
        settings = value;
    }

    public void Save(CurrencyDefinition definition, bool custom)
    {
        definition.Validate();
        var iso = CurrencyCatalog.All.FirstOrDefault(x => x.Code == definition.Code);
        if (iso is not null && (custom || iso.Name != definition.Name || iso.Decimals != definition.Decimals || iso.Symbol != definition.Symbol))
            throw new BusinessException("Use a unique code for a custom currency. ISO currency names, symbols and precision are supplied by the catalog.");
        if (iso is null && !custom)
            throw new BusinessException("Select an existing currency or complete the custom currency fields.");

        var next = new CurrencyPreferences(definition, [.. settings.Definitions.Where(x => x.Code != definition.Code), definition]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(next, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, path, true);
            settings = next;
        }
        finally { File.Delete(temp); }
    }

    private sealed record CurrencyPreferences(CurrencyDefinition? Default, CurrencyDefinition[] Definitions);
}
