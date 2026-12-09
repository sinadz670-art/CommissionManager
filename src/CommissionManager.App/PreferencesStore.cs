using CommissionManager.Domain;
using System.IO;
using System.Text.Json;
using CommissionManager.Infrastructure;

namespace CommissionManager.App;

public enum DisplayTheme { System, Light, Dark }

public sealed record Preferences(DisplayTheme Theme, bool Automatic, string BackupFolder, int Retention);

public sealed class PreferencesStore(DatabaseLocation location)
{
    private readonly string path = Path.Combine(location.Settings, "settings.json");
    public Preferences Current { get; private set; } = new(DisplayTheme.System, true, location.Backups, 30);

    public void Load()
    {
        if (!File.Exists(path)) return;
        var loaded = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path))
            ?? throw new InvalidDataException(EditionText.Get("TheApplicationSettingsFileIsInvalid"));
        if (!Enum.IsDefined(loaded.Theme) || loaded.Retention is < 1 or > 3650
            || string.IsNullOrWhiteSpace(loaded.BackupFolder) || !Path.IsPathFullyQualified(loaded.BackupFolder))
            throw new InvalidDataException(EditionText.Get("TheApplicationSettingsFileIsInvalid"));
        Current = loaded;
    }

    public void Save(Preferences value)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, path, true);
            Current = value;
        }
        finally { File.Delete(temporary); }
    }
}
