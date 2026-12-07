using System.Globalization;

namespace CommissionManager.Domain;

public static class PersianDates
{
    public static IReadOnlyList<string> Months { get; } = Array.AsReadOnly(new[]
    {
        "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
        "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"
    });

    public static (int Year, int Month) YearMonth(DateOnly date)
    {
        var calendar = new PersianCalendar();
        DateTime value = date.ToDateTime(TimeOnly.MinValue);
        return (calendar.GetYear(value), calendar.GetMonth(value));
    }

    public static string Date(DateOnly date)
    {
        var calendar = new PersianCalendar();
        DateTime value = date.ToDateTime(TimeOnly.MinValue);
        return Digits(FormattableString.Invariant($"{calendar.GetYear(value):0000}/{calendar.GetMonth(value):00}/{calendar.GetDayOfMonth(value):00}"));
    }

    public static bool TryDate(string? text, out DateOnly date)
    {
        date = default;
        string[] parts = Latin(text?.Trim() ?? "").Split('/');
        if (parts.Length != 3 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int year)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int month)
            || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int day))
            return false;
        try
        {
            date = DateOnly.FromDateTime(new PersianCalendar().ToDateTime(year, month, day, 0, 0, 0, 0));
            return true;
        }
        catch (ArgumentOutOfRangeException) { return false; }
    }

    public static string Digits(string value) => string.Concat(value.Select(c => c is >= '0' and <= '9' ? (char)('۰' + c - '0') : c));
    public static string Latin(string value) => string.Concat(value.Select(c => c switch
    {
        >= '۰' and <= '۹' => (char)('0' + c - '۰'),
        >= '٠' and <= '٩' => (char)('0' + c - '٠'),
        '٫' => '.',
        '٬' => ',',
        _ => c
    }));

    public static string Number(decimal value) => Digits(value.ToString("#,0.############################", CultureInfo.InvariantCulture)
        .Replace(',', '٬').Replace('.', '٫'));

    public static string Period(PeriodDetails item) =>
        $"{Months[item.Month - 1]} {Digits(item.Year.ToString(CultureInfo.InvariantCulture))} · {item.Campaign} · نسخه {Number(item.Revision)}";
}
