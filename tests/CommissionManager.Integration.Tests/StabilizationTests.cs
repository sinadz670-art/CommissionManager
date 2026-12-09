using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CommissionManager.Integration.Tests;

public sealed class StabilizationTests : IAsyncLifetime
{
    private readonly DatabaseLocation location = new(Path.Combine(Path.GetTempPath(), "CM-audit-" + Guid.NewGuid()));
    private LocalStorage Storage => new(location);

    public Task InitializeAsync() => Storage.Initialize();

    public Task DisposeAsync()
    {
        Directory.Delete(location.Root, true);
        return Task.CompletedTask;
    }

    [Theory]
    [InlineData("DROP TRIGGER LockPeriodUPDATE")]
    [InlineData("ALTER TABLE Sellers RENAME COLUMN Name TO Altered")]
    [InlineData("DROP INDEX IX_SellerPerformances_SellerId")]
    public async Task RestoreRejectsBackupsWithMissingSchemaProtection(string alteration)
    {
        string backup = await Storage.Backup(location.Backups);
        await using (var connection = new SqliteConnection($"Data Source={backup};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = alteration;
            await command.ExecuteNonQueryAsync();
        }
        var original = await File.ReadAllBytesAsync(location.FilePath);
        await Assert.ThrowsAsync<BusinessException>(() => Storage.Restore(backup));
        Assert.Equal(original, await File.ReadAllBytesAsync(location.FilePath));
        Assert.Single(await Storage.Backups(location.Backups));
    }

    [Fact]
    public async Task RestoreRejectsMissingSnapshotEvenWhenSchemaMatches()
    {
        var store = new CommissionStore(location, ApprovedRules.CreateEngine());
        var rules = new MethodRules([new("Standard Tier", 100, 100, 25)],
            [new("Standard Tier", 2, 100)], [new("Standard Tier", 1, 100)]);
        var method = await store.SaveMethod(0, "Audit", rules);
        await store.SaveSeller(new(0, "Synthetic seller", "", "SIM-1", 1, SellerStatus.Active, method,
            new(1000, 1, 10, 10)));
        var start = new DateOnly(2026, 12, 6);
        var (year, month) = EnglishDates.YearMonth(start);
        long id = await store.SavePeriod(new(0, year, month, "Audit", start, start, ""));
        await store.AddParticipants(id);
        await store.FinalizePeriod(id);
        string backup = await Storage.Backup(location.Backups);
        await using (var c = new SqliteConnection($"Data Source={backup};Pooling=False"))
        {
            await c.OpenAsync();
            await using var cmd = c.CreateCommand();
            cmd.CommandText = "SELECT sql FROM sqlite_schema WHERE name='LockCalculationSnapshotsDELETE'";
            string trigger = (string)(await cmd.ExecuteScalarAsync())!;
            cmd.CommandText = "DROP TRIGGER LockCalculationSnapshotsDELETE; DELETE FROM CalculationSnapshots;";
            await cmd.ExecuteNonQueryAsync();
            cmd.CommandText = trigger;
            await cmd.ExecuteNonQueryAsync();
        }
        var original = await File.ReadAllBytesAsync(location.FilePath);
        await Assert.ThrowsAsync<BusinessException>(() => Storage.Restore(backup));
        Assert.Equal(original, await File.ReadAllBytesAsync(location.FilePath));
        Assert.Single((await store.Report(id)).Sellers);
    }

    [Fact]
    public async Task AuditReadsOnlyNewestRequestedEvents()
    {
        var store = new CommissionStore(location, ApprovedRules.CreateEngine());
        var rules = new MethodRules([new("Standard Tier", 100, 100, 25)],
            [new("Standard Tier", 2, 100)], [new("Standard Tier", 1, 100)]);
        for (int i = 0; i < 4; i++)
            await store.SaveMethod(0, $"Audit {i}", rules);
        var rows = await store.AuditTrail(2);
        Assert.Equal(2, rows.Count);
        Assert.Contains("Audit 3", rows[0].Detail);
        Assert.Contains("Audit 2", rows[1].Detail);
        Assert.Equal(4, (await store.AuditTrail()).Count);
    }
}
