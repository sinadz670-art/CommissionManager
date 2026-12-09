using System.Globalization;
using CommissionManager.Application;
using CommissionManager.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using System.Collections.Concurrent;

namespace CommissionManager.Infrastructure;

public sealed class LocalStorage(DatabaseLocation location) : ILocalStorage
{
    public async Task Initialize() => await location.Run(async () =>
    {
        Directory.CreateDirectory(Path.GetDirectoryName(location.FilePath)!);
        Directory.CreateDirectory(location.Backups);
        Directory.CreateDirectory(location.Settings);
        await using var db = location.Open();
        await InitializeDatabase(db, File.Exists(location.FilePath));
        return true;
    });

    public Task<StorageInfo> Information() => location.Run(async () =>
    {
        await using var db = location.Open();
        string migration = (await db.Database.GetAppliedMigrationsAsync()).LastOrDefault() ?? "";
        return new StorageInfo(location.FilePath, new FileInfo(location.FilePath).Length, migration);
    });

    public Task<string> Backup(string destination) => location.Run(() =>
        Task.FromResult(CreateBackup(destination, "manual")));

    public Task<IReadOnlyList<BackupEntry>> Backups(string destination) => location.Run(() =>
        Task.FromResult<IReadOnlyList<BackupEntry>>(Directory.Exists(destination)
            ? Directory.EnumerateFiles(destination, "commission-*.db")
                .Select(x => new FileInfo(x)).OrderByDescending(x => x.LastWriteTime)
                .Select(x => new BackupEntry(x.FullName, x.LastWriteTime, x.Length)).ToArray()
            : Array.Empty<BackupEntry>()));

    public Task<string?> DailyBackup(string destination, int retention, DateOnly date) => location.Run(() =>
    {
        if (retention is < 1 or > 3650) throw new BusinessException(EditionText.Get("KeepBetween1And3650DailyBackups"));
        Directory.CreateDirectory(destination);
        string stamp = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string name = $"commission-daily-{stamp}.db";
        string path = Path.Combine(destination, name);
        string? created = null;
        if (!File.Exists(path))
            created = CreateBackup(destination, "daily", name);
        else
            ValidateFile(path, true);

        var older = Directory.EnumerateFiles(destination, "commission-daily-????-??-??.db")
            .Where(file => DateOnly.TryParseExact(Path.GetFileNameWithoutExtension(file)["commission-daily-".Length..],
                "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            .OrderByDescending(Path.GetFileName, StringComparer.Ordinal).Skip(retention);
        foreach (string item in older)
            File.Delete(item);
        return Task.FromResult(created);
    });

    public async Task Restore(string source) => await location.Run(async () =>
    {
        string original = Path.GetFullPath(source);
        if (string.Equals(original, location.FilePath, StringComparison.OrdinalIgnoreCase))
            throw new BusinessException(EditionText.Get("ChooseABackupFileOutsideTheActiveDatabase"));
        string stage = Path.Combine(Path.GetDirectoryName(location.FilePath)!, $"restore-{Guid.NewGuid():N}.db");

        try
        {
            MoveData(original, stage, SqliteOpenMode.ReadWriteCreate);
            ValidateFile(stage, true);
            await using (var db = OpenAt(stage))
                await db.Database.MigrateAsync();
            ValidateFile(stage, true);
            string safety = CreateBackup(location.Backups, "before-restore");
            try
            {
                MoveData(stage, location.FilePath, SqliteOpenMode.ReadWrite);
                ValidateFile(location.FilePath, true);
            }
            catch
            {
                MoveData(safety, location.FilePath, SqliteOpenMode.ReadWrite);
                ValidateFile(location.FilePath, true);
                throw;
            }
        }
        finally { File.Delete(stage); }
        return true;
    });

    private async Task InitializeDatabase(CommissionDb db, bool existing)
    {
        if (existing)
        {
            ValidateFile(location.FilePath, false);
            var applied = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
            var known = db.Database.GetMigrations().ToArray();
            if (applied.Except(known).Any())
                throw new BusinessException(EditionText.Get("ThisDatabaseRequiresANewerVersionOfCommissionManager"));
            if (applied.Length == 0 && HasUserTables(location.FilePath))
                throw new BusinessException(EditionText.Get("TheDatabaseFormatCouldNotBeRecognized"));
            if ((await db.Database.GetPendingMigrationsAsync()).Any())
                CreateBackup(location.Backups, "before-migration", requireSchema: false);
        }

        await db.Database.MigrateAsync();
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode = WAL;");
        ValidateFile(location.FilePath, true);
    }

    private string CreateBackup(string destination, string kind, string? fixedName = null, bool requireSchema = true)
    {
        Directory.CreateDirectory(destination);
        string name = fixedName ?? $"commission-{kind}-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.db";
        string file = Path.Combine(destination, name);
        string pending = file + $".{Guid.NewGuid():N}.tmp";
        try
        {
            MoveData(location.FilePath, pending, SqliteOpenMode.ReadWriteCreate);
            ValidateFile(pending, requireSchema);
            File.Move(pending, file);
            return file;
        }
        finally { File.Delete(pending); }
    }

    private static CommissionDb OpenAt(string path) => new(new DbContextOptionsBuilder<CommissionDb>()
        .UseSqlite(DatabaseLocation.Connection(path))
        .Options);

    private static void MoveData(string source, string destination, SqliteOpenMode mode)
    {
        using var input = new SqliteConnection(DatabaseLocation.Connection(source, SqliteOpenMode.ReadOnly));
        using var output = new SqliteConnection(DatabaseLocation.Connection(destination, mode));
        input.Open();
        output.Open();
        input.BackupDatabase(output);
    }

    private static bool HasUserTables(string path)
    {
        using var connection = new SqliteConnection(DatabaseLocation.Connection(path, SqliteOpenMode.ReadOnly));
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT EXISTS (SELECT 1 FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT LIKE '__EFMigrations%')";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) == 1;
    }

    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> Schemas = new();

    private static IReadOnlyDictionary<string, string> RequiredSchema(string migration) => Schemas.GetOrAdd(migration, version =>
    {
        using var reference = new SqliteConnection("Data Source=:memory:");
        reference.Open();
        using var db = new CommissionDb(new DbContextOptionsBuilder<CommissionDb>().UseSqlite(reference).Options);
        db.GetService<IMigrator>().Migrate(version);
        return ReadSchema(reference);
    });

    private static Dictionary<string, string> ReadSchema(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT name, sql FROM sqlite_schema
            WHERE sql IS NOT NULL AND name NOT GLOB 'sqlite_*' AND name NOT GLOB '__EFMigrations*'
            """;
        using var reader = command.ExecuteReader();
        var schema = new Dictionary<string, string>(StringComparer.Ordinal);
        while (reader.Read())
            schema.Add(reader.GetString(0), reader.GetString(1).Replace("\r\n", "\n").Trim());
        return schema;
    }

    private static void ValidateFile(string path, bool requireSchema)
    {
        using var connection = new SqliteConnection(DatabaseLocation.Connection(path, SqliteOpenMode.ReadOnly));
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA application_id";
        if (Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) != EditionProfile.DatabaseApplicationId)
            throw new BusinessException(EditionText.Get("DatabaseEditionMismatch"));
        command.CommandText = "PRAGMA integrity_check";
        if (!Equals(command.ExecuteScalar(), "ok"))
            throw new BusinessException(EditionText.Get("TheDatabaseDidNotPassTheIntegrityCheck"));
        command.CommandText = "PRAGMA foreign_key_check";
        using (var reader = command.ExecuteReader())
            if (reader.Read()) throw new BusinessException(EditionText.Get("TheDatabaseContainsInvalidReferences"));
        if (!requireSchema) return;

        using var db = OpenAt(path);
        var applied = db.Database.GetAppliedMigrations().ToArray();
        if (applied.Length == 0 || !applied.SequenceEqual(db.Database.GetMigrations().Take(applied.Length)))
            throw new BusinessException(EditionText.Get("TheBackupIsIncompatibleWithThisEdition"));
        var actual = ReadSchema(connection);
        if (RequiredSchema(applied[^1]).Any(expected => !actual.TryGetValue(expected.Key, out string? sql) || sql != expected.Value))
            throw new BusinessException(EditionText.Get("TheDatabaseSchemaOrFinancialProtectionsAreInvalid"));
        command.CommandText = """
            SELECT EXISTS (
                SELECT 1 FROM SalesPeriods p WHERE p.Status = 1 AND NOT EXISTS
                    (SELECT 1 FROM SellerPerformances s WHERE s.PeriodId = p.Id)
                UNION ALL
                SELECT 1 FROM SellerPerformances s JOIN SalesPeriods p ON s.PeriodId = p.Id
                LEFT JOIN CalculationSnapshots cs ON cs.PerformanceId = s.Id
                LEFT JOIN CommissionResults cr ON cr.PerformanceId = s.Id
                LEFT JOIN SupervisorResults sr ON sr.PerformanceId = s.Id
                WHERE p.Status = 1 AND (cs.PerformanceId IS NULL OR cr.PerformanceId IS NULL OR sr.PerformanceId IS NULL))
            """;
        if (Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) != 0)
            throw new BusinessException(EditionText.Get("FinalizedFinancialRecordsInTheBackupAreIncomplete"));
        if (!actual.ContainsKey("MethodComponents")) return;
        command.CommandText = """
            SELECT EXISTS (
                SELECT 1 FROM SellerPerformances s JOIN SalesPeriods p ON p.Id = s.PeriodId
                JOIN CommissionMethodVersions v ON v.Id = s.MethodVersionId AND v.Dynamic = 1
                JOIN MethodComponents c ON c.VersionId = v.Id
                LEFT JOIN PerformanceComponents a ON a.PerformanceId = s.Id AND a.ComponentId = c.ComponentId
                LEFT JOIN ComponentPayables r ON r.PerformanceId = s.Id AND r.ComponentId = c.ComponentId
                WHERE a.PerformanceId IS NULL OR (p.Status = 1 AND r.PerformanceId IS NULL)
            )
            """;
        if (Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) != 0)
            throw new BusinessException(EditionText.Get("PeriodComponentRecordsInTheBackupAreIncomplete"));
    }
}
