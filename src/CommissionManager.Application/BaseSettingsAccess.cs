using System.Text.Json;

namespace CommissionManager.Application;

public enum BaseSettingsAccessResult { Allowed, IncorrectPassword, ConfigurationUnavailable }

public sealed class BaseSettingsAccess(string configurationPath)
{
    public BaseSettingsAccessResult Check(string enteredPassword)
    {
        try
        {
            using var file = File.OpenRead(configurationPath);
            using var document = JsonDocument.Parse(file);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return BaseSettingsAccessResult.ConfigurationUnavailable;

            var candidates = document.RootElement.EnumerateObject()
                .Where(property => property.NameEquals("baseSettingsPassword")).ToArray();
            if (candidates.Length != 1 || candidates[0].Value.ValueKind != JsonValueKind.String)
                return BaseSettingsAccessResult.ConfigurationUnavailable;

            string? expected = candidates[0].Value.GetString();
            if (string.IsNullOrWhiteSpace(expected))
                return BaseSettingsAccessResult.ConfigurationUnavailable;

            return string.Equals(expected, enteredPassword, StringComparison.Ordinal)
                ? BaseSettingsAccessResult.Allowed
                : BaseSettingsAccessResult.IncorrectPassword;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException
            or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            return BaseSettingsAccessResult.ConfigurationUnavailable;
        }
    }
}
