using System.Globalization;

namespace CommissionManager.Domain;

public static class EnglishDates
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    public static IReadOnlyList<string> Months { get; } = Array.AsReadOnly(English.DateTimeFormat.MonthNames.Take(12).ToArray());
    public static (int Year, int Month) YearMonth(DateOnly date) => (date.Year, date.Month);
    public static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static bool TryDate(string? text, out DateOnly date) =>
        DateOnly.TryParseExact(Latin(text?.Trim() ?? ""), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    public static string Digits(string value) => value;
    public static string Latin(string value) => string.Concat(value.Select(c => c switch
    {
        >= '\u06F0' and <= '\u06F9' => (char)('0' + c - '\u06F0'),
        >= '\u0660' and <= '\u0669' => (char)('0' + c - '\u0660'),
        '\u066B' => '.',
        '\u066C' => ',',
        _ => c
    }));

    public static string Number(decimal value) => value.ToString("#,0.############################", CultureInfo.InvariantCulture);

    public static string Period(PeriodDetails item) =>
        $"{Months[item.Month - 1]} {item.Year} · {item.Campaign} · v{item.Revision} · {item.Currency.Code}";
}
