using ClosedXML.Excel;
using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Infrastructure;
using CommissionManager.Reporting;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CommissionManager.Integration.Tests;

public sealed class ProductRateWorkflowTests : IAsyncLifetime
{
    private readonly DatabaseLocation location = new(Path.Combine(Path.GetTempPath(), $"CM-v121-{Guid.NewGuid():N}"));
    private CommissionStore Store => new(location, ApprovedRules.CreateEngine());
    private static readonly DateOnly Day = new(2026, 12, 8);

    public Task InitializeAsync() => new LocalStorage(location).Initialize();
    public Task DisposeAsync()
    {
        Directory.Delete(location.Root, true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task MethodDefaultsFollowVersionsAndSellerOverridesFollowStableIdentifiers()
    {
        var sales = Sales("Sales", 1000);
        var retail = Recruitment(ComponentType.RetailRecruitmentReward, 90);
        var wholesale = Recruitment(ComponentType.WholesaleRecruitmentReward, 80);
        var a = Product("Product A", 101);
        var b = Product("Product B", 200);
        var c = Product("Product C", 400);
        var d = Product("Product D", 500);
        var first = await SaveMethod(0, "First", [sales, retail, wholesale]);
        var secondSales = Sales("Only sales of second method", 2000);
        var second = await SaveMethod(0, "Second", [secondSales, a, b, c]);
        var thirdSales = Sales("Only sales", 3000);
        var third = await SaveMethod(0, "Third", [thirdSales]);
        var seller = await Store.SaveSeller(Fixture(first));

        Assert.Equal(new[] { sales.Id, retail.Id, wholesale.Id }, (await Assign(first, seller, 1)).Select(x => x.Rule.Id));
        await Store.SaveSeller(Fixture(second, seller) with { ComponentDefaults = [new(b.Id, Reward: 777)] });
        var original = await Assign(second, seller, 2);
        Assert.Equal(new long?[] { 2000, 101, 777, 400 }, Amounts(original));

        var version = (await Store.Method(second)).Method.VersionId;
        var bEdited = b with { DisplayName = "Product B renamed", DefaultStandard = new(b.Id, Reward: 300) };
        await SaveMethod(second, "Second", [d, bEdited, secondSales, c with { DefaultStandard = new(c.Id, Reward: 401) }], version);
        var latest = await Assign(second, seller, 3);
        Assert.Equal(new[] { d.Id, b.Id, secondSales.Id, c.Id }, latest.Select(x => x.Rule.Id));
        Assert.Equal("Product B renamed", latest[1].Rule.DisplayName);
        Assert.Equal(new long?[] { 500, 777, 2000, 401 }, Amounts(latest));
        Assert.Equal(new long?[] { 2000, 101, 777, 400 }, Amounts(original));

        await Assert.ThrowsAsync<BusinessException>(() => Store.SaveSeller(Fixture(second, seller) with
        { ExpectedMethodVersion = version }));
        await Assert.ThrowsAsync<BusinessException>(() => Store.SaveSeller(Fixture(third, seller) with
        { ComponentDefaults = [new(b.Id, Reward: 123)] }));
        await Store.SaveSeller(Fixture(third, seller));
        Assert.Equal(thirdSales.Id, Assert.Single(await Assign(third, seller, 4)).Rule.Id);
        await Store.SaveSeller(Fixture(second, seller));
        Assert.Equal(777, (await Assign(second, seller, 5)).Single(x => x.Rule.Id == b.Id).Standard!.Reward);
        await Store.SaveSeller(Fixture(second, seller) with { ResetComponentDefaults = [b.Id] });
        Assert.Equal(300, (await Assign(second, seller, 6)).Single(x => x.Rule.Id == b.Id).Standard!.Reward);
        Assert.DoesNotContain((await Store.Sellers()).Single().ComponentDefaults ?? [], x => x.ComponentId == b.Id);
    }

    [Theory]
    [InlineData("IRR", 1)]
#if INTERNATIONAL_EDITION
    [InlineData("USD", 100)]
    [InlineData("KWD", 1000)]
#endif
    public async Task PercentageProductRewardsUseMinorUnitRoundingAndMatchExcel(string code, int scale)
    {
        var a = Product("Product A", 101);
        var b = Product("Product B", 501);
        var c = Product("Product C", 741);
        long method = await SaveMethod(0, "Three products", [a,b,c], currencyCode: code);
        long seller = await Store.SaveSeller(Fixture(method));
        long period = await NewPeriod("Percentage products", code);
        await Store.AddParticipants(period, [seller]);
        long id = Assert.Single(await Store.Participants(period)).Id;
        await Store.SaveComponentPerformance(period, id, 0, 0,
            [new(a.Id, Quantity: 5), new(b.Id, Quantity: 10), new(c.Id, Quantity: 4)]);
        await Store.FinalizePeriod(period);
        var report = await Store.Report(period);
        var sellerReport = Assert.Single(report.Sellers);
        Assert.Equal(new decimal?[] { 51m, 651m, 0m }, sellerReport.Components!.Select(x => x.Amount));
        Assert.Equal(702m, report.TotalPayable);
        Assert.Equal(702m, report.ProductSales);
        Assert.Equal(0m, report.Supervisor);
        Assert.All(sellerReport.Components!, row => Assert.Equal(0m, row.SupervisorAmount));
        Assert.Equal(50m, sellerReport.Components![0].Recruitment!.Levels.Single(x => x.Achieved).Multiplier);
        Assert.Equal(130m, sellerReport.Components![1].Recruitment!.Levels.Single(x => x.Achieved).Multiplier);

        string workbookPath = Path.Combine(location.Root, "products.xlsx");
        new SellerWorkbook().Save(sellerReport, workbookPath);
        using var workbook = new XLWorkbook(workbookPath);
        var reward = workbook.Worksheets.SelectMany(x => x.CellsUsed())
            .Where(x => x.GetString() == EditionText.Get("ProductRewardRate")).ToArray();
        Assert.Equal(3, reward.Length);
        foreach (var cell in reward) Assert.Equal(0.5m, cell.CellRight().GetValue<decimal>());
        var effective = workbook.Worksheets.SelectMany(x => x.CellsUsed())
            .Where(x => x.GetString() == EditionText.Get("ApplicableProductRate")).ToArray();
        Assert.Equal(3, effective.Length);
        Assert.Equal(0.5m, effective[0].CellRight().GetValue<decimal>());
        Assert.Equal(1.3m, effective[1].CellRight().GetValue<decimal>());
        Assert.Equal("—", effective[2].CellRight().GetString());

        var totals = workbook.Worksheets.SelectMany(x => x.CellsUsed()).Where(x =>
            x.GetString() == EditionText.Get("TotalSellerBenefits")).ToArray();
        Assert.Contains(totals, x => x.CellRight().GetValue<decimal>() == 702m / scale);

        var revision = (await Store.Method(method)).Method.VersionId;
        await SaveMethod(method, "New rules", [a with { DefaultStandard = new(a.Id, Reward: 50000) }, c], revision, code);
        Assert.Equal(702m, (await Store.Report(period)).TotalPayable);
        Assert.Equal(3, (await Store.Report(period)).Sellers.Single().Components!.Count);
    }

    [Fact]
    public async Task MissingBaseAndReinterpretingLegacyIdentifierAreRejected()
    {
        var rate = Product("Percentage", 7);
        await Assert.ThrowsAsync<BusinessException>(() => SaveMethod(0, "Incomplete", [rate with { DefaultStandard = null }]));
        await Assert.ThrowsAsync<BusinessException>(() => SaveMethod(0, "Negative", [rate with { DefaultStandard = new(rate.Id, Reward: -1) }]));
        var fixedRule = MethodComponent.Create(ComponentType.ProductSales, "Legacy fixed") with
            { Products = [new("Fixed tier", 5, 125)] };
        long original = await SaveMethod(0, "Fixed method", [fixedRule]);
        long seller = await Store.SaveSeller(Fixture(original));
        var version = (await Store.Method(original)).Method.VersionId;
        await Assert.ThrowsAsync<BusinessException>(() => SaveMethod(original, "Legacy fixed",
            [rate with { Id = fixedRule.Id, DefaultStandard = new(fixedRule.Id, Reward: 200) }], version));
        var assigned = Assert.Single(await Assign(original, seller, 1));
        Assert.Equal(125, assigned.Rule.Products.Single().Reward);
        Assert.Null(assigned.Standard);
    }

    [Fact]
    public async Task MigrationPreservesV120FixedRewardSnapshotAndStillFinalizesAnExistingDraft()
    {
        var fixedRule = MethodComponent.Create(ComponentType.ProductSales, "Legacy fixed product") with
            { Products = [new("Fixed tier", 5, 247)] };
        long method = await SaveMethod(0, "Legacy rewards", [fixedRule]);
        long seller = await Store.SaveSeller(Fixture(method));
        var finalized = await FillPeriod("Finalized v1.2.0");
        var draft = await FillPeriod("Draft v1.2.0");
        await Store.FinalizePeriod(finalized);
        // Represent a v1.2.0 snapshot while preserving the exact protected trigger definition.
        string trigger = (string)(await Sql("SELECT sql FROM sqlite_schema WHERE name = 'LockCalculationSnapshotsUPDATE'"))!;
        await Sql("DROP TRIGGER LockCalculationSnapshotsUPDATE");
        await Sql("UPDATE CalculationSnapshots SET ReportJson = json_set(ReportJson, '$.EngineVersion', '1.2.0')");
        await Sql(trigger);
        string snapshot = (string)(await Sql("SELECT ReportJson FROM CalculationSnapshots"))!;
        await Sql("""
            DROP TRIGGER LockAssignedSupervisorRates;
            ALTER TABLE SellerSettings DROP COLUMN SupervisorOverridesJson;
            ALTER TABLE SellerPerformances DROP COLUMN SupervisorOverridesJson;
            DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%_ComponentSupervisorRates';
            ALTER TABLE MethodComponents DROP COLUMN SupervisorPercent;
            ALTER TABLE MethodComponents DROP COLUMN DefaultTarget;
            ALTER TABLE MethodComponents DROP COLUMN DefaultRate;
            ALTER TABLE MethodComponents DROP COLUMN DefaultReward;
            ALTER TABLE MethodComponents DROP COLUMN UsesRewardRate;
            DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%_MethodComponentDefaultsAndProductRates';
            """);
        var storage = new LocalStorage(location);
        await storage.Initialize();
        Assert.Single(await storage.Backups(location.Backups), backup => backup.Path.Contains("before-migration", StringComparison.Ordinal));
        Assert.Equal(snapshot, await Sql("SELECT ReportJson FROM CalculationSnapshots"));
        var historical = Assert.Single((await Store.Report(finalized)).Sellers);
        Assert.Equal("1.2.0", historical.EngineVersion);
        Assert.Equal(247m, historical.Calculation.Benefits);
        Assert.False(Assert.Single(historical.Components!).Assignment.Rule.UsesRewardRate);
        await Store.FinalizePeriod(draft);
        Assert.Equal(247m, (await Store.Report(draft)).ProductSales);
        Assert.Equal(0m, (await Store.Report(draft)).Supervisor);

        async Task<long> FillPeriod(string name)
        {
            var period = await NewPeriod(name);
            await Store.AddParticipants(period, [seller]);
            long id = Assert.Single(await Store.Participants(period)).Id;
            await Store.SaveComponentPerformance(period, id, 0, 0, [new(fixedRule.Id, Quantity: 19)]);
            return period;
        }
    }

    private async Task<object?> Sql(string sql)
    {
        await using var connection = new SqliteConnection($"Data Source={location.FilePath};Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteScalarAsync();
    }

    [Fact]
    public async Task SameMethodCanReplaceFixedProductForNewAssignmentsWithoutChangingEitherOlderVersion()
    {
        var sales = Sales("Sales", 1000);
        long method = await SaveMethod(0, "Versioned product plan", [sales]);
        long seller = await Store.SaveSeller(Fixture(method));
        var noProducts = await Assign(method, seller, 1);
        var fixedProduct = MethodComponent.Create(ComponentType.ProductSales, "Existing product") with
        { Products = [new("Five", 5, 247)] };
        await SaveMethod(method, "Versioned product plan", [sales, fixedProduct], (await Store.Method(method)).Method.VersionId);
        long oldPeriod = await NewPeriod("Original fixed-product period");
        await Store.AddParticipants(oldPeriod, [seller]);
        long participant = Assert.Single(await Store.Participants(oldPeriod)).Id;
        await Store.SaveComponentPerformance(oldPeriod, participant, 0, 0, [new(sales.Id), new(fixedProduct.Id, Quantity: 10)]);
        await Store.FinalizePeriod(oldPeriod);
        string snapshot = (string)(await Sql("SELECT ReportJson FROM CalculationSnapshots"))!;

        var converted = Product(fixedProduct.DisplayName, 101);
        var second = Product("Second product", 301);
        var third = Product("Third product", 500);
        await SaveMethod(method, "Versioned product plan", [sales, converted, second, third], (await Store.Method(method)).Method.VersionId);
        await Store.SaveSeller(Fixture(method, seller) with { ComponentDefaults = [new(second.Id, Reward: 321)] });
        var latest = await Assign(method, seller, 2);
        Assert.Equal(new[] { converted.Id, second.Id, third.Id }, latest.Skip(1).Select(x => x.Rule.Id));
        Assert.Equal(new long?[] { 101, 321, 500 }, latest.Skip(1).Select(x => x.Standard!.Reward));
        var firstPeriod = (await Store.Periods()).Single(x => x.Campaign == "Test period 1");
        var firstParticipant = Assert.Single(await Store.Participants(firstPeriod.Id));
        Assert.DoesNotContain(await Store.ParticipationComponents(firstPeriod.Id, firstParticipant.Id), x => x.Rule.Type == ComponentType.ProductSales);
        Assert.Single(noProducts);
        Assert.Equal(snapshot, await Sql("SELECT ReportJson FROM CalculationSnapshots"));
        Assert.Equal(247m, (await Store.Report(oldPeriod)).ProductSales);
    }

    [Theory]
    [InlineData("IRR", 1)]
#if INTERNATIONAL_EDITION
    [InlineData("USD", 100)]
    [InlineData("KWD", 1000)]
#endif
    public async Task SupervisorSharesUseRoundedPayoutAndStayIndependent(string code, int scale)
    {
        var sales = Sales("Sales", 100) with { SupervisorPercent = 25,
            Commission = [new(FinancialLimits.Standard, 100, 100, 99)] };
        var retail = Recruitment(ComponentType.RetailRecruitmentReward, 105) with { SupervisorPercent = 10 };
        var wholesale = Recruitment(ComponentType.WholesaleRecruitmentReward, 201) with { SupervisorPercent = 50 };
        var a = Product("First", 101) with { SupervisorPercent = 50 };
        var b = Product("Second", 101) with { SupervisorPercent = 25 };
        var c = Product("Third", 101) with { SupervisorPercent = 15 };
        MethodComponent[] rules = [sales, retail, wholesale, a, b, c];
        long method = await SaveMethod(0, "Shares", rules, currencyCode: code);
        var seller = Fixture(method) with { SupervisorOverrides = new Dictionary<string, decimal> { [c.Id] = 0 } };
        long sid = await Store.SaveSeller(seller);
        long period = await NewPeriod("Commission", code);
        await Store.AddParticipants(period, [sid]);
        long id = Assert.Single(await Store.Participants(period)).Id;
        await Assert.ThrowsAsync<SqliteException>(() => Sql("UPDATE SellerPerformances SET SupervisorOverridesJson=NULL"));
        var version = (await Store.Method(method)).Method.VersionId;
        await SaveMethod(method, "New", [c with { SupervisorPercent = 77 }, b, a, wholesale, retail, sales], version, code);
        var saved = Assert.Single(await Store.Sellers());
        Assert.Equal(0, saved.SupervisorOverrides![c.Id]);
        await Store.SaveSeller(saved with { ComponentDefaults = [], ResetSupervisorOverrides = [c.Id] });
        Assert.Null(Assert.Single(await Store.Sellers()).SupervisorOverrides);
        await Store.SaveComponentPerformance(period, id, 0, 0, [new(sales.Id, 10000), new(retail.Id, Quantity: 1),
            new(wholesale.Id, Quantity: 1), new(a.Id, Quantity: 5), new(b.Id, Quantity: 5), new(c.Id, Quantity: 5)]);
        await Store.FinalizePeriod(period);
        var report = await Store.Report(period);
        var row = Assert.Single(report.Sellers);
        Assert.Equal(new decimal?[] { 100, 105, 201, 51, 51, 51 }, row.Components!.Select(x => x.Amount));
        Assert.Equal(new decimal?[] { 25, 11, 101, 26, 13, 0 }, row.Components!.Select(x => x.SupervisorAmount));
        Assert.Equal(176, report.Supervisor);
        Assert.Equal(559, report.Benefits);
        Assert.Equal(735, report.TotalPayable);
        var revision = await Store.RevisePeriod(period, "Verify assigned rates");
        Assert.Equal(176, (await Store.Report(revision)).Supervisor);
        var path = Path.Combine(location.Root, "shares.xlsx");
        new SellerWorkbook().Save(report, path);
        using var book = new XLWorkbook(path);
        var sheet = book.Worksheet(1);
        Assert.Equal(.50m, sheet.Cell(9, 7).GetValue<decimal>());
        Assert.Equal(26m / scale, sheet.Cell(9, 9).GetValue<decimal>());
        Assert.Equal(0m, sheet.Cell(11, 7).GetValue<decimal>());
        Assert.Equal(176m / scale, sheet.CellsUsed().Single(x => x.GetString() == EditionText.Get("TotalSupervisorCommission")).CellRight(8).GetValue<decimal>());
        string sellerFile = Path.Combine(location.Root, "private.xlsx");
        new SellerWorkbook().Save(row, sellerFile);
        using var sellerBook = new XLWorkbook(sellerFile);
        Assert.DoesNotContain(sellerBook.Worksheet(1).CellsUsed(), x => x.GetString().Contains("مسئول فروش") ||
            x.GetString().Contains("supervisor", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(ReportLayout.Seller(row).SelectMany(x => x.Rows).SelectMany(x => x),
            x => x.Text.Contains("مسئول فروش") || x.Text.Contains("supervisor", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AllZeroRatesFinalizeExportAndRestore(bool overridePositive)
    {
        var rules = new[] { Sales("Base", 100), Recruitment(ComponentType.RetailRecruitmentReward, 105),
            Recruitment(ComponentType.WholesaleRecruitmentReward, 200), Product("Widget", 100) }
            .Select(x => x with { SupervisorPercent = overridePositive ? 12.3456m : 0 }).ToArray();
        var method = await SaveMethod(0, "Zero", rules);
        var seller = Fixture(method) with { SupervisorOverrides = overridePositive ? rules.ToDictionary(x => x.Id, _ => 0m) : null };
        await Store.SaveSeller(seller);
        var period = await NewPeriod("Zero");
        await Store.AddParticipants(period);
        var id = Assert.Single(await Store.Participants(period)).Id;
        await Store.SaveComponentPerformance(period, id, 0, 0, rules.Select(x => x.Type == ComponentType.PeriodCommission
            ? new ComponentInput(x.Id, Sales: 10000) : new ComponentInput(x.Id, Quantity: 5)).ToArray());
        await Store.FinalizePeriod(period);
        var storage = new LocalStorage(location);
        var file = await storage.Backup(location.Backups);
        await storage.Restore(file);
        Assert.All(await Store.ParticipationComponents(period, id), c => Assert.Equal(0m, c.SupervisorPercent));
        if (overridePositive) Assert.Equal(4, Assert.Single(await Store.Sellers()).SupervisorOverrides!.Count);
        var report = await Store.Report(period);
        Assert.Equal(455m, report.Benefits);
        Assert.Equal(0m, report.Supervisor);
        Assert.Equal(455m, report.TotalPayable);
        var output = Path.Combine(location.Root, "zero.xlsx");
        new SellerWorkbook().Save(report, output);
        using var book = new XLWorkbook(output);
        foreach (int i in Enumerable.Range(6, 4))
        {
            Assert.Equal(XLDataType.Number, book.Worksheet(1).Cell(i, 7).DataType);
            Assert.Equal(0m, book.Worksheet(1).Cell(i, 9).GetValue<decimal>());
        }
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("0.00001")]
    [InlineData("10001")]
    public async Task InvalidSharesAreRejectedBeforePersistence(string input)
    {
        decimal value = decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture);
        var rule = Product("Item", 10);
        await Assert.ThrowsAsync<BusinessException>(() => SaveMethod(0, "Bad", [rule with { SupervisorPercent = value }]));
        var id = await SaveMethod(0, "Valid", [rule]);
        await Assert.ThrowsAsync<BusinessException>(() => Store.SaveSeller(Fixture(id) with
            { SupervisorOverrides = new Dictionary<string, decimal> { [rule.Id] = value } }));
        Assert.Empty(await Store.Sellers());
    }

    [Fact]
    public async Task MigrationKeepsTierSalesUntilAnExplicitOverrideReplacesThem()
    {
        var sale = Sales("Legacy sales", 100) with
        {
            Commission = [new(FinancialLimits.Standard, 100, 100, 30), new("High", 120, 150, 40)]
        };
        var method = await SaveMethod(0, "Legacy", [sale]);
        long sellerId = await Store.SaveSeller(Fixture(method));
        async Task<long> Participating(string name)
        {
            var id = await NewPeriod(name);
            await Store.AddParticipants(id, [sellerId]);
            var row = Assert.Single(await Store.Participants(id));
            await Store.SaveComponentPerformance(id, row.Id, 0, 0, [new(sale.Id, 10000)]);
            return id;
        }
        var original = await Participating("Original");
        var draft = await Participating("Existing draft");
        await Store.FinalizePeriod(original);
        var raw = await Sql("SELECT ReportJson FROM CalculationSnapshots");
        await Sql("""
            DROP TRIGGER LockAssignedSupervisorRates;
            ALTER TABLE SellerSettings DROP COLUMN SupervisorOverridesJson;
            ALTER TABLE SellerPerformances DROP COLUMN SupervisorOverridesJson;
            ALTER TABLE MethodComponents DROP COLUMN SupervisorPercent;
            DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%_ComponentSupervisorRates';
            """);
        await new LocalStorage(location).Initialize();
        var seller = Fixture(method, sellerId);
        await Store.SaveSeller(seller with { SupervisorOverrides = new Dictionary<string, decimal> { [sale.Id] = 0 } });
        var zero = await Participating("Zero override");
        await Store.SaveSeller(seller with { SupervisorOverrides = new Dictionary<string, decimal> { [sale.Id] = 10 } });
        var share = await Participating("New payout rate");
        Assert.Equal(0m, (await Store.Report(zero)).Supervisor);
        Assert.Equal(15m, (await Store.Report(share)).Supervisor);
        Assert.Equal(150m, (await Store.Report(share)).Benefits);
        Assert.Equal(40m, (await Store.Report(draft)).Supervisor);
        Assert.Equal(40m, (await Store.Report(original)).Supervisor);
        Assert.Equal(raw, await Sql("SELECT ReportJson FROM CalculationSnapshots"));
    }

    private static MethodComponent Sales(string name, long target)
    {
        var result = MethodComponent.Create(ComponentType.PeriodCommission, name);
        return result with { Commission = [new(FinancialLimits.Standard, 100, 100, 0)], DefaultStandard = new(result.Id, target, 1) };
    }

    private static MethodComponent Recruitment(ComponentType type, long reward)
    {
        var result = MethodComponent.Create(type);
        return result with { Recruitment = [new(FinancialLimits.Standard, 1, 100)], DefaultStandard = new(result.Id, Reward: reward) };
    }

    private static MethodComponent Product(string name, long reward)
    {
        var result = MethodComponent.CreateForConfiguration(ComponentType.ProductSales, name);
        return result with { Recruitment = [new("Five", 5, 50), new("Ten", 10, 130)], DefaultStandard = new(result.Id, Reward: reward) };
    }

    private static SellerDetails Fixture(long method, long id = 0) =>
        new(id, "Synthetic seller", "", "DEMO", 0, SellerStatus.Active, method, new(1, 0, 0, 0))
        { ComponentDefaults = [] };

    private Task<long> SaveMethod(long id, string name, IReadOnlyList<MethodComponent> rules, long version = 0, string currencyCode = "IRR")
    {
#if INTERNATIONAL_EDITION
        var currency = currencyCode == "IRR" ? CurrencyDefinition.Legacy : CurrencyCatalog.All.Single(x => x.Code == currencyCode);
        return Store.SaveMethod(id, name, MethodRules.Configured(rules), version, currency);
#else
        return Store.SaveMethod(id, name, MethodRules.Configured(rules), version);
#endif
    }

    private Task<long> NewPeriod(string name, string currencyCode = "IRR")
    {
        var (year, month) = EditionDates.YearMonth(Day);
        var period = new PeriodDetails(0, year, month, name, Day, Day, "");
#if INTERNATIONAL_EDITION
        period = period with { Currency = currencyCode == "IRR" ? CurrencyDefinition.Legacy : CurrencyCatalog.All.Single(x => x.Code == currencyCode) };
#endif
        return Store.SavePeriod(period);
    }

    private async Task<IReadOnlyList<AssignedComponent>> Assign(long method, long seller, int number)
    {
        Assert.Equal(method, (await Store.Sellers()).Single(x => x.Id == seller).MethodId);
        long period = await NewPeriod("Test period " + number);
        Assert.Equal(1, await Store.AddParticipants(period, [seller]));
        return await Store.ParticipationComponents(period, Assert.Single(await Store.Participants(period)).Id);
    }

    private static IEnumerable<long?> Amounts(IEnumerable<AssignedComponent> components) =>
        components.Select(x => x.Standard?.Reward ?? x.Standard?.SalesTarget);
}
