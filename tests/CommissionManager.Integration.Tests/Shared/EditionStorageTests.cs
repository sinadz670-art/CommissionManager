using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CommissionManager.Integration.Tests;

public sealed class EditionStorageTests
{
    [Fact]
    public async Task RejectsCrossEditionRestoreBeforeTouchingTheActiveDatabase()
    {
        string root = Path.Combine(Path.GetTempPath(), $"CM-edition-test-{Guid.NewGuid():N}");
        try
        {
            var location = new DatabaseLocation(root);
            var storage = new LocalStorage(location);
            await storage.Initialize();
            var before = await storage.Information();
            string backup = await storage.Backup(location.Backups);

            await using (var connection = new SqliteConnection($"Data Source={backup};Pooling=False"))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = "PRAGMA application_id";
                Assert.Equal((long)EditionProfile.DatabaseApplicationId, await command.ExecuteScalarAsync());
                command.CommandText = EditionProfile.IsInternational ? "PRAGMA application_id = 0" : "PRAGMA application_id = 1129137486";
                await command.ExecuteNonQueryAsync();
            }

            var error = await Assert.ThrowsAsync<BusinessException>(() => storage.Restore(backup));
            Assert.Equal(EditionText.Get("DatabaseEditionMismatch"), error.Message);
            Assert.Equal(before, await storage.Information());
            Assert.Single(await storage.Backups(location.Backups));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
