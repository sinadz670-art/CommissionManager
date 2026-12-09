using System.Globalization;
using System.Resources;

namespace CommissionManager.Domain;

public static class EditionProfile
{
#if INTERNATIONAL_EDITION
    public const bool IsInternational = true;
    public const string Name = "International";
    public const string LocalDataDirectory = "CommissionManager-English";
    public const string Mutex = @"Local\CommissionManager.English.Desktop";
    public const string UiCultureName = "en-US";
    public const string TestProfilePrefix = "CMEN-";
    public const int DatabaseApplicationId = 0x434D454E;
#else
    public const bool IsInternational = false;
    public const string Name = "Persian";
    public const string LocalDataDirectory = "CommissionManager";
    public const string Mutex = @"Local\CommissionManager.Desktop";
    public const string UiCultureName = "fa-IR";
    public const string TestProfilePrefix = "CM-";
    public const int DatabaseApplicationId = 0; // Existing Persian databases predate application IDs.
#endif
}

public static class EditionText
{
    private static readonly ResourceManager resources = new("CommissionManager.Domain.EditionStrings", typeof(EditionText).Assembly);
    private static readonly CultureInfo culture = CultureInfo.GetCultureInfo(EditionProfile.UiCultureName);

    public static string Get(string key) => resources.GetString(key, culture)
        ?? throw new MissingManifestResourceException($"Unknown localization key: {key}");
}
