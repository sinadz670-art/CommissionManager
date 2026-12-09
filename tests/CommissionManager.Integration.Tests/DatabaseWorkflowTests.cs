using ClosedXML.Excel;
using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Engine;
using CommissionManager.Infrastructure;
using CommissionManager.Reporting;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CommissionManager.Integration.Tests;

public sealed class DatabaseWorkflowTests : IAsyncLifetime
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "CommissionManager.Tests", Guid.NewGuid().ToString("N"));
    private static readonly MethodRules Rules = new([new("Standard Tier", 100, 100, 30), new("برتر", 120, 120, 50)],
        [new("Standard Tier", 2, 100), new("طلایی", 4, 250)], [new("Standard Tier", 1, 100)]);
    private DatabaseLocation location = null!;
    private LocalStorage storage = null!;
    private CommissionStore store = null!;

    public async Task InitializeAsync()
    {
        location = new DatabaseLocation(root);
        storage = new LocalStorage(location);
        store = new CommissionStore(location, ApprovedRules.CreateEngine());
        await storage.Initialize();
    }
    public Task DisposeAsync()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task PersistFinancialSnapshotsAndProtectOriginalWhenRulesAndSellerChange()
    {
        var data = await Prepare();
        await store.FinalizePeriod(data.Period);
        var original = (await store.Report(data.Period)).Sellers.Single();
        Assert.Equal(14_400_000m, original.Calculation.Commission);
        Assert.Equal(6_000_000m, original.Calculation.Supervisor);
        Assert.Equal(16_900_000m, original.Calculation.Benefits);

        var version = await store.Method(data.Method);
        await store.SaveMethod(data.Method, "Add Method", Rules with { Commission = [new("Standard Tier", 100, 100, 10)] }, version.Method.VersionId);
        var permanent = (await store.Sellers()).Single();
        await store.SaveSeller(permanent with { Name = "نام جدید", Status = SellerStatus.Archived });
        await Assert.ThrowsAsync<BusinessException>(() => store.SavePerformance(data.Period, data.Performance.Id, data.Performance.Input with { Sales = 0 }));
        await Assert.ThrowsAsync<BusinessException>(() => store.DeleteMethod(data.Method));

        var reopened = new DatabaseLocation(root);
        await new LocalStorage(reopened).Initialize();
        var reopenedStore = new CommissionStore(reopened, new CommissionEngine());
        var stored = (await reopenedStore.Report(data.Period)).Sellers.Single();
        Assert.Equal(original.Calculation.Benefits, stored.Calculation.Benefits);
        Assert.Equal(original.Calculation.Supervisor, stored.Calculation.Supervisor);
        Assert.Equal("آرمان", stored.Seller.Name);
        Assert.Equal("Method اصلی", stored.Seller.Method);
        Assert.Equal(2, stored.Rules.Commission.Count);
        Assert.Equal(PeriodStatus.Finalized, stored.Period.Status);
        Assert.NotNull(stored.Period.FinalizedAt);
        Assert.Equal(CurrencyUnit.Rial, stored.Policy.Currency);
        Assert.Equal("1.0.0", stored.EngineVersion);
        Assert.Contains(await store.AuditTrail(), x => x.Operation == "Finalize Period");
    }

    [Fact]
    public async Task RevisionClonesPerformanceAndPreservesBothReports()
    {
        var data = await Prepare();
        await store.FinalizePeriod(data.Period);
        long correction = await store.RevisePeriod(data.Period, "اصلاح Sales amount");
        await Assert.ThrowsAsync<BusinessException>(() => store.RevisePeriod(data.Period, "اصلاح دیگر"));
        var copy = (await store.Participants(correction)).Single();
        Assert.Equal(data.Performance.Input, copy.Input);
        Assert.Equal(data.Performance.Standard, copy.Standard);
        Assert.Equal(data.Performance.MethodVersionId, copy.MethodVersionId);
        await store.SavePerformance(correction, copy.Id, copy.Input with { Sales = 1_000_000_000 });
        await store.FinalizePeriod(correction);
        Assert.Equal(1_200_000_000, (await store.Report(data.Period)).Sales);
        var revised = await store.Report(correction);
        Assert.Equal(1_000_000_000, revised.Sales);
        Assert.Equal(2, revised.Period.Revision);
        Assert.Equal(data.Period, revised.Period.PreviousPeriodId);
        Assert.Equal(2, (await store.CompareSeller(data.Seller)).Count);
    }

    [Fact]
    public async Task SupportsIndependentPeriodsAndPreventDuplicateSellerCodes()
    {
        var data = await Prepare();
        var current = (await store.Sellers()).Single();
        await Assert.ThrowsAsync<BusinessException>(() => store.SaveSeller(current with { Id = 0, Code = "a1۲" }));
        var first = (await store.Periods()).Single();
        var second = await store.SavePeriod(first with { Id = 0, Campaign = "طرح دیگر" });
        Assert.NotEqual(data.Period, second);
        Assert.Equal(2, (await store.Periods()).Count);
        Assert.Equal(0, await store.AddParticipants(data.Period));
        Assert.Equal(1, await store.AddParticipants(second, [current.Id]));
        Assert.Equal(0, (await store.Participants(second)).Single().Input.Sales);
        Assert.Equal(1_200_000_000, (await store.Participants(data.Period)).Single().Input.Sales);
    }

    [Fact]
    public async Task MissingApprovalRollsBackAndWorkspaceRemainsEditable()
    {
        var data = await Prepare();
        var unapproved = new CommissionStore(location, new CommissionEngine());
        await Assert.ThrowsAsync<BusinessException>(() => unapproved.FinalizePeriod(data.Period));
        Assert.Equal(PeriodStatus.Draft, (await store.Periods()).Single().Status);
        await store.SavePerformance(data.Period, data.Performance.Id, data.Performance.Input with { Sales = 42 });
        Assert.Equal(42, (await store.Report(data.Period)).Sales);
    }

    [Fact]
    public async Task BackupRestorationAndDailyRetention()
    {
        var data = await Prepare();
        await store.FinalizePeriod(data.Period);
        var backup = await storage.Backup(location.Backups);
        var before = (await store.Sellers()).Single();
        await store.SaveSeller(before with { Name = "پس از پشتیبان" });
        await storage.Restore(backup);
        Assert.Equal(before, (await store.Sellers()).Single());
        Assert.Equal(14_400_000m, (await store.Report(data.Period)).Commission);
        Assert.Contains(await storage.Backups(location.Backups), x => x.Path.Contains("before-restore"));
        DateOnly date = new(2026, 12, 6);
        Assert.NotNull(await storage.DailyBackup(location.Backups, 2, date));
        Assert.Null(await storage.DailyBackup(location.Backups, 2, date));
        await storage.DailyBackup(location.Backups, 2, date.AddDays(1));
        await storage.DailyBackup(location.Backups, 2, date.AddDays(2));
        Assert.Equal(2, (await storage.Backups(location.Backups)).Count(x => x.Path.Contains("commission-daily-")));
        var invalid = Path.Combine(root, "invalid.db");
        await File.WriteAllTextAsync(invalid, "not a database");
        await Assert.ThrowsAnyAsync<Exception>(() => storage.Restore(invalid));
        Assert.Equal(before, (await store.Sellers()).Single());
    }

    [Fact]
    public async Task ExcelMatchesFinalizedReportAndContainsFormattedNumbers()
    {
        var data = await Prepare();
        await store.FinalizePeriod(data.Period);
        var report = (await store.Report(data.Period)).Sellers.Single();
        var exporter = new SellerWorkbook();
        string path = Path.Combine(root, exporter.DefaultName(report));
        exporter.Save(report, path);
        using var book = new XLWorkbook(path);
        var sheet = book.Worksheet(1);
        Assert.False(sheet.RightToLeft);
        Assert.Equal(XLPaperSize.A4Paper, sheet.PageSetup.PaperSize);
        var total = sheet.CellsUsed().Single(c => c.GetString() == "Total seller benefits").CellRight();
        Assert.Equal(XLDataType.Number, total.DataType);
        Assert.Equal(report.Calculation.Benefits, total.GetValue<decimal>());
        var rate = sheet.CellsUsed().Single(c => c.GetString() == "Effective commission rate").CellRight();
        Assert.Equal(report.Calculation.EffectiveRate / 100, rate.GetValue<decimal>());
        Assert.EndsWith("%", rate.Style.NumberFormat.Format);
        Assert.Contains(sheet.CellsUsed(), c => c.GetString() == "No upper limit");
        Assert.DoesNotContain(sheet.CellsUsed(), c => c.HasFormula);
    }

    [Fact]
    public async Task MigrationEnforcesSqliteIntegerStorageAndFinalizedLock()
    {
        var data = await Prepare();
        await store.FinalizePeriod(data.Period);
        Assert.EndsWith("InternationalCurrencySnapshots", (await storage.Information()).Migration);
        await using var connection = new SqliteConnection($"Data Source={location.FilePath};Foreign Keys=True;Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT typeof(Sales), typeof(Rate), typeof(Commission) FROM SellerPerformances CROSS JOIN CommissionResults";
        await using (var row = await command.ExecuteReaderAsync())
        {
            Assert.True(await row.ReadAsync());
            Assert.Equal("integer", row.GetString(0));
            Assert.Equal("integer", row.GetString(1));
            Assert.Equal("integer", row.GetString(2));
        }
        command.CommandText = "UPDATE SellerPerformances SET Sales = 0";
        await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync());
        command.CommandText = "DELETE FROM CalculationSnapshots";
        await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync());
    }

    [Fact]
    public async Task ExcelPreservesAmountsBeyondItsNumericPrecision()
    {
        long method = await store.SaveMethod(0, "Method سقف", Rules with
        {
            Commission = [new("Standard Tier", 100, 100, 100), new("طلایی", 120, 9_999.1234m, 10_000)]
        });
        var data = await Prepare(method, rate: 99.9999m);
        await store.SavePerformance(data.Period, data.Performance.Id,
            data.Performance.Input with { Sales = FinancialLimits.MaxInput - 99 });
        await store.FinalizePeriod(data.Period);
        var report = (await store.Report(data.Period)).Sellers.Single();
        Assert.Equal(99_991_134_008_756_001m, report.Calculation.Commission);
        string path = Path.Combine(root, "large-report.xlsx");
        new SellerWorkbook().Save(report, path);
        using var workbook = new XLWorkbook(path);
        var sheet = workbook.Worksheet(1);
        var amount = sheet.CellsUsed().Single(c => c.GetString() == "Commission earned").CellRight();
        Assert.Equal(XLDataType.Text, amount.DataType);
        Assert.Equal(report.Period.Currency.Format(report.Calculation.Commission!.Value, true), amount.GetString());
    }

    private async Task<(long Method, long Seller, long Period, Participant Performance)> Prepare(long? assignedMethod = null, decimal rate = 1)
    {
        long method = assignedMethod ?? await store.SaveMethod(0, "Method اصلی", Rules);
        Assert.Contains(await store.Methods(), option => option.Id == method);
        var standard = new StandardValues(1_000_000_000, rate, 1_000_000, 600_000);
        long seller = await store.SaveSeller(new SellerDetails(0, "آرمان", "کارشناس", "A12", 30, SellerStatus.Active, method, standard));
        Assert.True(EnglishDates.TryDate("2026-11-22", out var start));
        long period = await store.SavePeriod(new PeriodDetails(0, start.Year, start.Month, "طرح آذر", start, start.AddDays(12), ""));
        Assert.Equal(1, await store.AddParticipants(period));
        var performance = (await store.Participants(period)).Single() with { Input = new PerformanceInput(1_200_000_000, 11, 10, 4, 0) };
        await store.SavePerformance(period, performance.Id, performance.Input);
        return (method, seller, period, performance);
    }
}
