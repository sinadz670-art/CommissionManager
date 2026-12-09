using ClosedXML.Excel;
using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Infrastructure;
using CommissionManager.Reporting;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CommissionManager.Integration.Tests;

public sealed class InternationalCurrencyTests : IAsyncLifetime
{
    private readonly DatabaseLocation location = new(Path.Combine(Path.GetTempPath(), $"CMEN-currency-{Guid.NewGuid():N}"));
    private CommissionStore Store => new(location, ApprovedRules.CreateEngine());
    private LocalStorage Storage => new(location);

    public Task InitializeAsync() => Storage.Initialize();
    public Task DisposeAsync()
    {
        Directory.Delete(location.Root, recursive: true);
        return Task.CompletedTask;
    }

    [Theory]
    [InlineData("USD", 2, "1,257.55", 125755, 12576, 3773)]
    [InlineData("EUR", 2, "1,257.54", 125754, 12575, 3773)]
    [InlineData("JPY", 0, "1,255", 1255, 126, 38)]
    [InlineData("KWD", 3, "1,257.564", 1257564, 125756, 37727)]
    [InlineData("TEST", 4, "1,257.5645", 12575645, 1257565, 377269)]
    public async Task RoundsEachPayableAndExportsExactMajorUnits(string code, int digits, string entered,
        long expectedSales, long expectedCommission, long expectedSupervisor)
    {
        var currency = code == "TEST" ? new CurrencyDefinition(code, "Test Credits", "TC", digits) : CurrencyCatalog.All.Single(x => x.Code == code);
        Assert.Equal(digits, currency.Decimals);
        Assert.True(currency.TryMinor(entered, out long sales));
        Assert.Equal(expectedSales, sales);

        var rules = Rules();
        long method = await Store.SaveMethod(0, "International test plan", MethodRules.Configured(rules), currency: currency);
        await Seller(method, rules);
        long period = await NewPeriod(currency);
        Assert.Equal(1, await Store.AddParticipants(period));
        long participant = (await Store.Participants(period)).Single().Id;
        await Store.SaveComponentPerformance(period, participant, 8, 2,
            [new(rules[0].Id, Sales: sales), new(rules[1].Id, Quantity: 3), new(rules[2].Id, Quantity: 6)]);
        await Store.FinalizePeriod(period);

        var actual = await Store.Report(period);
        var seller = Assert.Single(actual.Sellers);
        Assert.Equal(currency, seller.Period.Currency);
        Assert.Equal(CommissionManager.Engine.CurrencyUnit.International, seller.Policy.Currency);
        Assert.Equal(expectedCommission, seller.Calculation.Commission);
        Assert.Equal(expectedSupervisor, actual.Supervisor);
        Assert.Equal(new decimal?[] { expectedCommission, 152, 125 }, seller.Components!.Select(x => x.Amount));
        Assert.Equal(expectedCommission + 152 + 125 + expectedSupervisor, actual.TotalPayable);
        var path = Path.Combine(location.Root, "seller.xlsx");
        new SellerWorkbook().Save(seller, path);
        using var workbook = new XLWorkbook(path);
        var sheet = workbook.Worksheet(1);
        Assert.False(sheet.RightToLeft);
        var amount = sheet.CellsUsed().Single(x => x.GetString() == "Total seller benefits").CellRight();
        decimal scale = digits switch { 0 => 1m, 2 => 100m, 3 => 1000m, 4 => 10000m, _ => throw new ArgumentOutOfRangeException() };
        Assert.Equal((expectedCommission + 277) / scale, amount.GetValue<decimal>());
        Assert.Contains(code, amount.Style.NumberFormat.Format);
        Assert.DoesNotContain(sheet.CellsUsed(), x => x.GetString().Contains("supervisor", StringComparison.OrdinalIgnoreCase));
        var supervisorPath = Path.Combine(location.Root, "supervisor.xlsx");
        new SellerWorkbook().Save(actual, supervisorPath);
        using var supervisor = new XLWorkbook(supervisorPath);
        var supervisorSheet = supervisor.Worksheet(1);
        Assert.False(supervisorSheet.RightToLeft);
        Assert.Equal(expectedSupervisor / scale,
            supervisorSheet.CellsUsed().Single(x => x.GetString() == "Total supervisor commission").CellRight(8).GetValue<decimal>());
    }

    [Fact]
    public async Task CurrencyDefaultsAndDefinitionsCanChangeWithoutTouchingHistoricalAmounts()
    {
        var prefs = new CurrencyPreferencesStore(location);
        Assert.Null(prefs.Default);
        Assert.Equal("USD", CurrencyCatalog.Suggested.Code);
        var usd = CurrencyCatalog.Suggested;
        var eur = CurrencyCatalog.All.Single(c => c.Code == "EUR");
        var rules = Rules();
        prefs.Save(usd, false);
        long method = await Store.SaveMethod(0, "USD method", MethodRules.Configured(rules), currency: usd);
        long seller = await Seller(method, rules);
        long usdPeriod = await NewPeriod(prefs.Default!);
        await Store.AddParticipants(usdPeriod, [seller]);
        var participation = (await Store.Participants(usdPeriod)).Single();
        await Store.SaveComponentPerformance(usdPeriod, participation.Id, 0, 0,
            [new(rules[0].Id, Sales: 12_500), new(rules[1].Id), new(rules[2].Id, Quantity: 6)]);
        await Store.FinalizePeriod(usdPeriod);
        var before = await Store.Report(usdPeriod);
        prefs.Save(eur, false);
        var reopened = new CurrencyPreferencesStore(new DatabaseLocation(location.Root));
        reopened.Load();
        Assert.Equal(eur, reopened.Default);
        long eurPeriod = await NewPeriod(reopened.Default!);
        await Assert.ThrowsAsync<BusinessException>(() => Store.AddParticipants(eurPeriod, [seller]));
        Assert.Equal(0, await Store.AddParticipants(eurPeriod));
        await Assert.ThrowsAsync<BusinessException>(() => Store.FinalizePeriod(eurPeriod));
        var existingEuro = (await Store.Periods()).Single(x => x.Id == eurPeriod);
        await Assert.ThrowsAsync<BusinessException>(() => Store.SavePeriod(existingEuro with { Currency = usd }));
        Assert.Equal(usd, (await Store.Report(usdPeriod)).Period.Currency);
        Assert.Equal(before.TotalPayable, (await Store.Report(usdPeriod)).TotalPayable);
        var revision = await Store.RevisePeriod(usdPeriod, "Correction for test");
        Assert.Equal(usd, (await Store.Report(revision)).Period.Currency);

        var custom = new CurrencyDefinition("UNIT", "Original", "¤", 3);
        prefs.Save(custom, true);
        long recorded = await NewPeriod(custom);
        prefs.Save(custom with { Name = "Updated", Decimals = 2, Display = CurrencyDisplay.Code }, true);
        reopened.Load();
        Assert.Equal(2, reopened.Default!.Decimals);
        Assert.Equal(custom, (await Store.Report(recorded)).Period.Currency);
        await Assert.ThrowsAsync<BusinessException>(() => Store.SaveMethod(method, "USD method", MethodRules.Configured(rules),
            participation.MethodVersionId, eur));

        string backup = await Storage.Backup(location.Backups);
        await Storage.Restore(backup);
        var restored = await new CommissionStore(location, ApprovedRules.CreateEngine()).Report(usdPeriod);
        Assert.Equal(usd, restored.Period.Currency);
        Assert.Equal(before.TotalPayable, restored.TotalPayable);
        await using var connection = new SqliteConnection($"Data Source={location.FilePath};Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"UPDATE SalesPeriods SET CurrencyJson = NULL WHERE Id = {eurPeriod}";
        await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync());
        command.CommandText = $"SELECT typeof(Sales) || ':' || Sales FROM PerformanceComponents WHERE PerformanceId = {participation.Id} AND Sales > 0";
        Assert.Equal("integer:12500", await command.ExecuteScalarAsync());
    }

    [Theory]
    [InlineData(100000L, 120000L, 119999L)]
    [InlineData(100001L, 120002L, 120001L)]
    public async Task ReportsUseWholeMinorUnitBoundsWithExactTierSelection(long target, long sales, long upperMinor)
    {
        var usd = CurrencyCatalog.Suggested;
        var sale = MethodComponent.Create(ComponentType.PeriodCommission) with
        {
            Commission = [new(FinancialLimits.Standard, 100, 100, 30), new("High tier", 120, 200, 60)]
        };
        long method = await Store.SaveMethod(0, "Boundary", MethodRules.Configured([sale]), currency: usd);
        long seller = await Store.SaveSeller(new(0, "Boundary", "", "BOUND", 0, SellerStatus.Active, method, new(1, 0, 0, 0))
        { ComponentDefaults = [new(sale.Id, target, 1)] });
        long period = await NewPeriod(usd);
        await Store.AddParticipants(period, [seller]);
        long participant = (await Store.Participants(period)).Single().Id;
        await Store.SaveComponentPerformance(period, participant, 0, 0, [new(sale.Id, Sales: sales - 1)]);
        Assert.Equal(FinancialLimits.Standard, (await Store.Report(period)).Sellers.Single().Components!.Single().AchievedLevel);
        await Store.SaveComponentPerformance(period, participant, 0, 0, [new(sale.Id, Sales: sales)]);
        var report = (await Store.Report(period)).Sellers.Single();
        Assert.Equal("High tier", report.Components!.Single().AchievedLevel);
        var upperRow = ReportLayout.Seller(report)[1].Rows.Single(x => x[0].Text == "Maximum amount (inclusive)");
        Assert.Equal(upperMinor / 100m, upperRow[1].Value);
        Assert.Equal("No upper limit", upperRow[2].Text);
    }

    [Fact]
    public async Task RefusesAnUnmarkedForeignDatabaseBeforeReplacingCurrentData()
    {
        string other = Path.Combine(location.Root, "foreign.db");
        await using (var connection = new SqliteConnection($"Data Source={other};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE ForeignData(Id INTEGER PRIMARY KEY);";
            await command.ExecuteNonQueryAsync();
        }
        await Assert.ThrowsAsync<BusinessException>(() => Storage.Restore(other));
        Assert.Empty(await Store.Periods());
    }

    private static MethodComponent[] Rules()
    {
        var sales = MethodComponent.Create(ComponentType.PeriodCommission) with { Commission = [new(FinancialLimits.Standard,100,100,30)] };
        var retail = MethodComponent.Create(ComponentType.RetailRecruitmentReward) with
        { Recruitment = [new(FinancialLimits.Standard, 1, 100), new("Silver", 3, 150)] };
        var product = MethodComponent.Create(ComponentType.ProductSales) with { Products = [new("Five units", 5, 125), new("Ten units", 10, 400)] };
        return [sales, retail, product];
    }

    private Task<long> Seller(long method, IReadOnlyList<MethodComponent> rules) => Store.SaveSeller(new(0, "Synthetic seller", "Équipe 東京", "TEST-1",
        8, SellerStatus.Active, method, new(1, 0, 0, 0)) { ComponentDefaults = [new(rules[0].Id, 100, 10), new(rules[1].Id, Reward: 101)] });

    private Task<long> NewPeriod(CurrencyDefinition currency) =>
        Store.SavePeriod(new(0, 2026, 12, currency.Code, new(2026, 12, 9), new(2026, 12, 12), "") { Currency = currency });
}
