using ClosedXML.Excel;
using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Infrastructure;
using CommissionManager.Reporting;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CommissionManager.Integration.Tests;

public sealed class OwnerChangesTests : IAsyncLifetime
{
    private readonly DatabaseLocation location = new(Path.Combine(Path.GetTempPath(), "CM-owner-" + Guid.NewGuid().ToString("N")));
    private LocalStorage Storage => new(location);
    private CommissionStore Store => new(location, ApprovedRules.CreateEngine());
    private static MethodRules Rules(decimal next = 200) => new(
        [new("پایه", 75, 50, 25), new("Standard Tier", 100, 100, 30), new("Move upتر", next, 125, 72.3456m)],
        [new("Standard Tier", 2, 100)], [new("Standard Tier", 3, 100)]);

    public Task InitializeAsync() => Storage.Initialize();
    public Task DisposeAsync()
    {
        Directory.Delete(location.Root, true);
        return Task.CompletedTask;
    }

    [Fact]
    public void PasswordFileIsReloadedAndInvalidFilesFailClosed()
    {
        string path = Path.Combine(location.Root, "security.json");
        var policy = new BaseSettingsAccess(path);
        Assert.Equal(BaseSettingsAccessResult.ConfigurationUnavailable, policy.Check("test-original"));
        File.WriteAllText(path, """{"baseSettingsPassword":"test-original"}""");
        Assert.Equal(BaseSettingsAccessResult.Allowed, policy.Check("test-original"));
        Assert.Equal(BaseSettingsAccessResult.IncorrectPassword, policy.Check("test-wrong"));
        File.WriteAllText(path, """{"baseSettingsPassword":"custom-synthetic"}""");
        Assert.Equal(BaseSettingsAccessResult.IncorrectPassword, policy.Check("test-original"));
        Assert.Equal(BaseSettingsAccessResult.Allowed, policy.Check("custom-synthetic"));
        foreach (string invalid in new[] { "{", "null", """{"baseSettingsPassword":42}""",
            """{"baseSettingsPassword":""}""", """{"baseSettingsPassword":"test-original","baseSettingsPassword":"test-other"}""" })
        {
            File.WriteAllText(path, invalid);
            Assert.Equal(BaseSettingsAccessResult.ConfigurationUnavailable, policy.Check("test-original"));
        }
        using var exclusivelyOpen = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Equal(BaseSettingsAccessResult.ConfigurationUnavailable, policy.Check("test-original"));
    }

    [Theory]
    [InlineData(10_000_000, 200, 19_999_999)]
    [InlineData(10_000_001, 150, 15_000_001)]
    public async Task SellerWorkbookUsesInclusiveRialBoundariesWithoutDisclosingSupervisor(long target, int nextMultiplier, long expected)
    {
        const string upper = "Maximum amount (inclusive)";
        const string supervisor = "Supervisor multiplier";
        var (method, period, participant) = await Prepare(target, nextMultiplier);
        await Store.SavePerformance(period, participant.Id, participant.Input with { Sales = expected });
        var preview = (await Store.Report(period)).Sellers.Single();
        Assert.Equal("Standard Tier", preview.Calculation.Level);
        await Store.SavePerformance(period, participant.Id, participant.Input with { Sales = expected + 1 });
        await Store.FinalizePeriod(period);
        var result = await Store.Report(period);
        var seller = result.Sellers.Single();
        Assert.Equal("Move upتر", seller.Calculation.Level);
        var rows = ReportLayout.Seller(seller).SelectMany(section => section.Rows).ToArray();
        var ceilings = rows.Single(row => row[0].Text == upper);
        Assert.Equal(target - 1, ceilings[1].Value);
        Assert.Equal(expected, ceilings[2].Value);
        Assert.Equal("No upper limit", ceilings[3].Text);
        Assert.DoesNotContain(rows.SelectMany(row => row), cell => cell.Text == supervisor);
        Assert.Contains(ReportLayout.Supervisor(result).Rows.SelectMany(row => row), cell => cell.Text == supervisor);
        Assert.Equal(72.3456m, (await Store.Method(method)).Rules.Commission.Last().SupervisorMultiplier);
        Assert.Equal(Math.Round((expected + 1) * 0.00723456m, MidpointRounding.AwayFromZero), seller.Calculation.Supervisor);

        string workbookPath = Path.Combine(location.Root, "synthetic.xlsx");
        new SellerWorkbook().Save(seller, workbookPath);
        using var book = new XLWorkbook(workbookPath);
        var cells = book.Worksheet(1).CellsUsed();
        Assert.DoesNotContain(cells, cell => cell.GetString() == supervisor);
        Assert.Equal(expected, cells.Single(cell => cell.GetString() == upper).CellRight(2).GetValue<long>());
    }

    [Fact]
    public async Task PerformanceSaveKeepsAssignedMethodEvenWhenReplacementVersionIsActive()
    {
        var (method, period, participant) = await Prepare(10_000_000);
        long second = await Store.SaveMethod(0, "Add Method", Rules(150));
        var other = (await Store.Method(second)).Method.VersionId;
        var seller = (await Store.Sellers()).Single();
        await Store.SaveSeller(seller with { MethodId = second });
        var oldMethod = await Store.Method(method);
        await Store.SaveMethod(method, oldMethod.Method.Name, Rules(175), oldMethod.Method.VersionId);

        await using var connection = new SqliteConnection($"Data Source={location.FilePath};Foreign Keys=True;Pooling=False");
        await connection.OpenAsync();
        await using var update = connection.CreateCommand();
        update.CommandText = "UPDATE SellerPerformances SET MethodVersionId = $id";
        update.Parameters.AddWithValue("$id", other);
        await Assert.ThrowsAsync<SqliteException>(() => update.ExecuteNonQueryAsync());

        await Store.SavePerformance(period, participant.Id, participant.Input with { Sales = 6_500_000_000 });
        var reopened = new CommissionStore(new DatabaseLocation(location.Root), ApprovedRules.CreateEngine());
        var saved = (await reopened.Participants(period)).Single();
        Assert.Equal(6_500_000_000, saved.Input.Sales);
        Assert.Equal(participant.MethodVersionId, saved.MethodVersionId);
        await reopened.FinalizePeriod(period);
        Assert.Equal(participant.MethodVersionId, (await reopened.Report(period)).Sellers.Single().Seller.MethodVersionId);
    }

    [Fact]
    public async Task EarlierVerifiedBackupRestoresAndReceivesPeriodSettingsLocks()
    {
        var (_, period, participant) = await Prepare(10_000_000);
        await Store.FinalizePeriod(period);
        var saved = (await Store.Report(period)).Sellers.Single();
        string old = await Storage.Backup(location.Backups);
        await using (var connection = new SqliteConnection($"Data Source={old};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = LegacySchema.RemoveComponents + """
                DROP TRIGGER LockPerformanceStandardValues;
                DROP TRIGGER LockPerformanceMethodVersion;
                DELETE FROM __EFMigrationsHistory WHERE MigrationId IN
                    ('20261206000200_LockPerformanceMethodVersion', '20261207000100_LockPerformanceStandardValues');
                """;
            await command.ExecuteNonQueryAsync();
        }

        await Storage.Restore(old);
        Assert.EndsWith("InternationalCurrencySnapshots", (await Storage.Information()).Migration);
        var restored = (await Store.Report(period)).Sellers.Single();
        Assert.Equal(participant.MethodVersionId, restored.Seller.MethodVersionId);
        Assert.Equal(saved.Calculation.Supervisor, restored.Calculation.Supervisor);
        Assert.Equal(saved.Calculation.Commission, restored.Calculation.Commission);
        Assert.Contains(await Storage.Backups(location.Backups), x => Path.GetFileName(x.Path).Contains("before-restore"));
    }

    [Theory]
    [InlineData("SalesTarget")]
    [InlineData("Rate")]
    [InlineData("RetailReward")]
    [InlineData("WholesaleReward")]
    public async Task DatabaseRejectsChangesToEachAssignedStandardEvenInDraft(string column)
    {
        var (_, period, participant) = await Prepare(1_000_000_000);
        await using var connection = new SqliteConnection($"Data Source={location.FilePath};Foreign Keys=True;Pooling=False");
        await connection.OpenAsync();
        await using var update = connection.CreateCommand();
        update.CommandText = $"UPDATE SellerPerformances SET {column} = {column} + 1, Sales = 777 WHERE Id = $id";
        update.Parameters.AddWithValue("$id", participant.Id);
        var error = await Assert.ThrowsAsync<SqliteException>(() => update.ExecuteNonQueryAsync());
        Assert.Equal(1811, error.SqliteExtendedErrorCode);
        Assert.Contains("period standard values are immutable", error.Message);
        Assert.Equal(participant, (await Store.Participants(period)).Single());
    }

    [Fact]
    public async Task PerformanceEditsKeepAssignedStandardsAndNewParticipationCopiesUpdatedDefaults()
    {
        var (_, period, original) = await Prepare(1_000_000_000);
        var seller = (await Store.Sellers()).Single();
        long replacement = await Store.SaveMethod(0, "Add Method", Rules(150));
        var newSettings = new StandardValues(2_000_000_000, 2.25m, 400, 900);
        await Store.SaveSeller(seller with { Standard = newSettings, MethodId = replacement });
        Assert.Equal(0, await Store.AddParticipants(period, [seller.Id]));
        var entry = new PerformanceInput(1_234_567_890, 14, 11, 2, 3);
        await Store.SavePerformance(period, original.Id, entry);

        var reopened = new CommissionStore(new DatabaseLocation(location.Root), ApprovedRules.CreateEngine());
        var saved = (await reopened.Participants(period)).Single();
        Assert.Equal(original with { Input = entry }, saved);
        await reopened.FinalizePeriod(period);
        var finalized = (await reopened.Report(period)).Sellers.Single();
        Assert.Equal(12_345_679m, finalized.Calculation.Commission);
        Assert.Equal(3_703_704m, finalized.Calculation.Supervisor);
        Assert.Equal(12_345_979m, finalized.Calculation.Benefits);
        Assert.Equal(saved, finalized.Seller);

        var dates = finalized.Period;
        long newPeriod = await reopened.SavePeriod(new(0, dates.Year, dates.Month, "New period", dates.Start, dates.End, ""));
        await reopened.AddParticipants(newPeriod, [seller.Id]);
        var next = (await reopened.Participants(newPeriod)).Single();
        Assert.Equal(newSettings, next.Standard);
        Assert.Equal((await Store.Method(replacement)).Method.VersionId, next.MethodVersionId);

        string path = Path.Combine(location.Root, "assigned-values.xlsx");
        new SellerWorkbook().Save(finalized, path);
        using var workbook = new XLWorkbook(path);
        var cells = workbook.Worksheet(1).CellsUsed();
        Assert.Equal(12_345_979m, cells.Single(c => c.GetString() == "Total seller benefits").CellRight().GetValue<decimal>());
        Assert.Equal(12_345_679m, cells.Single(c => c.GetString() == "Commission earned").CellRight().GetValue<decimal>());
    }

    [Fact]
    public async Task UpgradingFromMethodLockPreservesExistingAssignedStandards()
    {
        var (_, period, participant) = await Prepare(1_000_000_000);
        string file = location.FilePath;
        await using (var connection = new SqliteConnection($"Data Source={file};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var prior = connection.CreateCommand();
            prior.CommandText = LegacySchema.RemoveComponents + """
                DROP TRIGGER LockPerformanceStandardValues;
                DELETE FROM __EFMigrationsHistory WHERE MigrationId = '20261207000100_LockPerformanceStandardValues';
                UPDATE SellerPerformances SET SalesTarget = 1_100_000_000, Rate = 12500, RetailReward = 150, WholesaleReward = 250;
                """;
            await prior.ExecuteNonQueryAsync();
        }

        await Storage.Initialize();
        Assert.EndsWith("InternationalCurrencySnapshots", (await Storage.Information()).Migration);
        Assert.Equal(participant with { Standard = new StandardValues(1_100_000_000, 1.25m, 150, 250) },
            (await Store.Participants(period)).Single());
        Assert.Single(await Storage.Backups(location.Backups), x => Path.GetFileName(x.Path).Contains("before-migration"));
    }

    private async Task<(long Method, long Period, Participant Participant)> Prepare(long target, decimal next = 200)
    {
        long method = await Store.SaveMethod(0, "Method آزمایشی", Rules(next));
        await Store.SaveSeller(new(0, "Seller آزمایشی", "آزمایشی", "TEST-01", 12, SellerStatus.Active, method, new(target, 1, 100, 200)));
        var day = new DateOnly(2026, 12, 6);
        var (year, month) = EnglishDates.YearMonth(day);
        long period = await Store.SavePeriod(new(0, year, month, "آزمایش", day, day.AddDays(2), ""));
        await Store.AddParticipants(period);
        return (method, period, (await Store.Participants(period)).Single());
    }
}
