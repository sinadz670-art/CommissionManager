using System.Globalization;
using System.Text.RegularExpressions;

namespace CommissionManager.Domain;

public static partial class NumericInput
{
    // Parse the user's digits and separators without an intermediate floating-point value.
    public static bool TryParse(string input, out decimal value)
    {
        string normalized = EnglishDates.Latin(input).Trim();
        value = 0;
        if (!NumberSyntax().IsMatch(normalized)) return false;
        normalized = normalized.Replace(",", "", StringComparison.Ordinal);
        if (!decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out value)) return false;

        // decimal.TryParse may silently round input exceeding its representable precision.
        return Canonical(normalized) == Canonical(value.ToString("0.############################", CultureInfo.InvariantCulture));
    }

    private static string Canonical(string text)
    {
        bool negative = text.StartsWith('-');
        string[] parts = text.TrimStart('+', '-').Split('.');
        string whole = parts[0].TrimStart('0');
        string fraction = parts.Length > 1 ? parts[1].TrimEnd('0') : "";
        string unsigned = (whole.Length == 0 ? "0" : whole) + (fraction.Length == 0 ? "" : "." + fraction);
        return negative && unsigned != "0" ? "-" + unsigned : unsigned;
    }

    // Rebuild grouping without parsing, so intermediate input, trailing zeros and a decimal point survive editing.
    public static string FormatEditing(string input, bool allowFraction)
    {
        string text = EnglishDates.Latin(input).Replace(",", "", StringComparison.Ordinal);
        int separator = text.IndexOf('.');
        string whole = separator < 0 ? text : text[..separator];
        string fraction = separator < 0 ? "" : text[separator..];
        if (whole.Any(c => c is < '0' or > '9') || (!allowFraction && separator >= 0)
            || (fraction.Length > 0 && fraction.Skip(1).Any(c => c is < '0' or > '9'))) return input;

        var formatted = new System.Text.StringBuilder();
        for (int i = 0; i < whole.Length; i++)
        {
            if (i > 0 && (whole.Length - i) % 3 == 0) formatted.Append(',');
            formatted.Append(whole[i]);
        }
        return formatted.Append(fraction).ToString();
    }

    [GeneratedRegex(@"^[+-]?(?:(?:[0-9]+|[0-9]{1,3}(?:,[0-9]{3})+)(?:\.[0-9]*)?|\.[0-9]+)$", RegexOptions.CultureInvariant)]
    private static partial Regex NumberSyntax();
}
