using ClosedXML.Excel;
using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Infrastructure;
using CommissionManager.Reporting;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CommissionManager.Integration.Tests;

public sealed class ComponentWorkflowTests : IAsyncLifetime
{
    private readonly DatabaseLocation location = new(Path.Combine(Path.GetTempPath(), "CM-components-" + Guid.NewGuid().ToString("N")));
    private CommissionStore Store => new(location, ApprovedRules.CreateEngine());
    private LocalStorage Storage => new(location);
    private static readonly DateOnly Day = new(2026, 12, 8);

    public Task InitializeAsync() => Storage.Initialize();
    public Task DisposeAsync()
    {
        Directory.Delete(location.Root, true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task IndependentComponentsFinalizeRoundAndExportWithoutSupervisorDisclosure()
    {
        var first = Sale("Commission اصلی", 120, 30);
        var second = Sale("Commission جانبی", 100, 100);
        var retail = MethodComponent.Create(ComponentType.RetailRecruitmentReward, "جذب ویژه") with
            { Recruitment = [new("Standard Tier", 2, 100), new("Move upتر", 4, 250)] };
        var productA = Product("محصول الف", 5_000_000);
        var productB = Product("محصول ب", 8_000_000);
        var productC = Product("محصول ج", 3_000_000);
        var rules = new[] { first, retail, productA, productB, productC, second };
        long method = await Store.SaveMethod(0, "Method مستقل", MethodRules.Configured(rules));
        var standards = new[] { new ComponentStandard(first.Id, 100, 1), new(second.Id, 100, 1), new(retail.Id, Reward: 101) };
        long sellerId = await AddSeller(method, standards);
        long period = await NewPeriod("Period مستقل");
        Assert.Equal(1, await Store.AddParticipants(period));
        var person = Assert.Single(await Store.Participants(period));
        var performance = new ComponentInput[]
        {
            new(first.Id, Sales: 1_000_000), new(second.Id, Sales: 150), new(retail.Id, Quantity: 4),
            new(productA.Id, Quantity: 5), new(productB.Id, Quantity: 6), new(productC.Id, Quantity: 9)
        };
        await Assert.ThrowsAsync<BusinessException>(() => Store.SavePerformance(period, person.Id, new(5, 0, 0, 0, 0)));
        await Assert.ThrowsAsync<BusinessException>(() => Store.SaveComponentPerformance(period, person.Id, 7, 3,
            [.. performance.Skip(1), new("foreign-component", 1)]));
        await Store.SaveComponentPerformance(period, person.Id, 7, 3, performance);
        await Store.RenamePeriodComponent(period, productA.Id, "محصول الف ـ نام Period");
        await RejectSql("UPDATE PerformanceComponents SET Target = 987 WHERE Target IS NOT NULL");
        await RejectSql("UPDATE MethodComponents SET DisplayName = 'edited'");
        await Store.FinalizePeriod(period);
        var report = await Store.Report(period);
        var seller = Assert.Single(report.Sellers);
        Assert.Equal(2, seller.SchemaVersion);
        Assert.Equal("1.2.0", seller.EngineVersion);
        Assert.Equal(rules.Select(x => x.Id), seller.Components!.Select(x => x.Assignment.Rule.Id));
        Assert.Equal(new decimal?[] { 12_000, 253, 5_000_000, 8_000_000, 3_000_000, 2 }, seller.Components!.Select(x => x.Amount));
        Assert.Equal(16_012_255m, report.Benefits);
        Assert.Equal(3_002m, report.Supervisor);
        Assert.Equal(16_015_257m, report.TotalPayable);
        Assert.Equal(16_000_000m, report.ProductSales);
        Assert.True(report.HasAmbiguousSales);
        Assert.Null((await Store.CompareSeller(sellerId)).Single().Sales);
        Assert.Equal(7, seller.Seller.Input.Customers);
        Assert.Equal(3, seller.Seller.Input.Invoices);
        Assert.Equal(6L, (long)(await Sql("SELECT count(*) FROM ComponentPayables WHERE typeof(Amount) = 'integer'"))!);

        var layout = ReportLayout.Seller(seller);
        Assert.Equal("محصول الف ـ نام Period (IRR)", layout[3].Title);
        Assert.DoesNotContain(layout, x => x.Title.Contains("عمده", StringComparison.Ordinal));
        var limits = layout[3].Rows.Single(x => x[0].Text == "Maximum units sold (inclusive)");
        Assert.Equal(4, limits[1].Value);
        Assert.Equal(9, limits[2].Value);
        Assert.True(limits[2].Achieved);
        Assert.Equal("No upper limit", limits[3].Text);
        var exporter = new SellerWorkbook();
        string sellerFile = Path.Combine(location.Root, "seller.xlsx");
        string supervisorFile = Path.Combine(location.Root, "supervisor.xlsx");
        exporter.Save(seller, sellerFile);
        exporter.Save(report, supervisorFile);
        using (var workbook = new XLWorkbook(sellerFile))
        {
            var sheet = workbook.Worksheet(1);
            Assert.False(sheet.RightToLeft);
            Assert.Equal(seller.Calculation.Benefits, sheet.CellsUsed().Single(c => c.GetString() == "Total seller benefits").CellRight().GetValue<decimal>());
            Assert.DoesNotContain(sheet.CellsUsed(), c => c.GetString().Contains("Supervisor", StringComparison.Ordinal));
            Assert.Equal(XLPaperSize.A4Paper, sheet.PageSetup.PaperSize);
        }
        using (var workbook = new XLWorkbook(supervisorFile))
        {
            var sheet = workbook.Worksheet(1);
            Assert.False(sheet.RightToLeft);
            Assert.Equal("Commission جانبی", sheet.Cell(7, 3).GetString());
            Assert.Equal(0.01m, sheet.Cell(7, 7).GetValue<decimal>());
            Assert.Equal(3_002m, sheet.CellsUsed().Single(c => c.GetString() == "Total supervisor commission").CellRight(8).GetValue<decimal>());
            Assert.DoesNotContain(sheet.CellsUsed(), c => c.GetString().Contains("محصول", StringComparison.Ordinal));
        }
        string json = (string)(await Sql("SELECT ReportJson FROM CalculationSnapshots"))!;

        await Assert.ThrowsAsync<BusinessException>(() => Store.RenamePeriodComponent(period, productA.Id, "نام غیرمجاز"));
        await Assert.ThrowsAsync<BusinessException>(() => Store.SaveComponentPerformance(period, person.Id, 1, 1, performance));
        await RejectSql("UPDATE PerformanceComponents SET Quantity = 1");
        await RejectSql("DELETE FROM ComponentPayables");
        await Store.SaveMethod(method, "Method تغییر یافته", MethodRules.Configured([second, first, productB]), person.MethodVersionId);
        var originalSeller = Assert.Single(await Store.Sellers());
        await Store.SaveSeller(originalSeller with { ComponentDefaults = [new(first.Id, 1_500, 2), new(second.Id, 2_000, 3)] });
        long revised = await Store.RevisePeriod(period, "آزمایش Version");
        var revisedPerson = Assert.Single(await Store.Participants(revised));
        var assigned = await Store.ParticipationComponents(revised, revisedPerson.Id);
        Assert.Equal(100, assigned[0].Standard!.SalesTarget);
        Assert.Equal("محصول الف ـ نام Period", assigned[2].Rule.DisplayName);
        Assert.Equal(5, assigned[2].Actual.Quantity);
        Assert.Equal(person.MethodVersionId, revisedPerson.MethodVersionId);
        await Store.SaveComponentPerformance(revised, revisedPerson.Id, 7, 3, performance.Select(x =>
            x.ComponentId == productA.Id ? x with { Quantity = 0 } : x).ToArray());
        await Store.FinalizePeriod(revised);
        Assert.Equal(11_012_255m, (await Store.Report(revised)).Benefits);
        Assert.Equal(json, await Sql($"SELECT ReportJson FROM CalculationSnapshots WHERE PerformanceId = {person.Id}"));
        Assert.Equal(report.Benefits, (await new CommissionStore(new(location.Root), ApprovedRules.CreateEngine()).Report(period)).Benefits);
    }

    [Fact]
    public async Task Version112UpgradePreservesExactLegacySnapshotAndTranslatesAllVersions()
    {
        var legacy = new MethodRules([new("Standard Tier", 100, 100, 30)],
            [new("Standard Tier", 2, 100)], [new("Standard Tier", 3, 100)]);
        long method = await Store.SaveMethod(0, "Method قدیمی", legacy);
        await AddSeller(method);
        long final = await NewPeriod("Finalized قدیمی");
        await Store.AddParticipants(final);
        var old = Assert.Single(await Store.Participants(final));
        await Store.SavePerformance(final, old.Id, new(1_000_000, 1, 1, 2, 3));
        await Store.FinalizePeriod(final);
        await Store.SaveMethod(method, "Method قدیمی", legacy with { Retail = [new("Standard Tier", 4, 100)] }, old.MethodVersionId);
        long draft = await NewPeriod("Draft قدیمی");
        await Store.AddParticipants(draft);
        var draftPerson = Assert.Single(await Store.Participants(draft));
        await Store.SavePerformance(draft, draftPerson.Id, new(1_234_567, 2, 1, 4, 3));
        // A true v1.1.2 snapshot has no explicit schema version or component fields.
        await Sql("DROP TRIGGER LockCalculationSnapshotsUPDATE");
        await Sql("UPDATE CalculationSnapshots SET ReportJson = json_remove(ReportJson, '$.SchemaVersion', '$.Components', '$.SalesForDashboard', '$.Rules.Components')");
        await Sql("""
            CREATE TRIGGER LockCalculationSnapshotsUPDATE BEFORE UPDATE ON CalculationSnapshots
            BEGIN SELECT RAISE(ABORT, 'immutable record'); END;
            """);
        string snapshot = (string)(await Sql("SELECT ReportJson FROM CalculationSnapshots"))!;
        await Sql(LegacySchema.RemoveComponents);
        await Storage.Initialize();
        var result = Assert.Single((await Store.Report(final)).Sellers);
        Assert.Equal(1, result.SchemaVersion);
        Assert.Null(result.Components);
        Assert.Equal(10_000m, result.Calculation.Commission);
        Assert.Equal(3_000m, result.Calculation.Supervisor);
        Assert.Equal(snapshot, await Sql("SELECT ReportJson FROM CalculationSnapshots"));
        Assert.Equal(6L, await Sql("SELECT count(*) FROM MethodComponents"));
        var current = await Store.ParticipationComponents(draft, draftPerson.Id);
        Assert.Equal(3, current.Count);
        Assert.Equal(1_234_567L, current[0].Actual.Sales);
        Assert.Equal(4, current[1].Rule.Recruitment.Single().MinimumCount);
        Assert.Single(await Storage.Backups(location.Backups), file => file.Path.Contains("before-migration"));
    }

    [Fact]
    public async Task ProductOnlyAndEmptyMethodsHaveNoSellerSpecificStandardFields()
    {
        var product = Product("کالای بزرگ", FinancialLimits.MaxInput);
        foreach (var components in new IReadOnlyList<MethodComponent>[] { [product], [] })
        {
            var method = await Store.SaveMethod(0, $"Method {components.Count}", MethodRules.Configured(components));
            var id = await AddSeller(method, [], "ONLY-" + components.Count);
            var period = await NewPeriod($"Period {components.Count}");
            await Store.AddParticipants(period, [id]);
            var person = Assert.Single(await Store.Participants(period));
            var assigned = await Store.ParticipationComponents(period, person.Id);
            Assert.Equal(components.Count, assigned.Count);
            Assert.All(assigned, x => Assert.Null(x.Standard));
            await Store.SaveComponentPerformance(period, person.Id, 0, 0,
                components.Select(x => new ComponentInput(x.Id, Quantity: 5)).ToArray());
            await Store.FinalizePeriod(period);
            var report = await Store.Report(period);
            Assert.Equal(components.Count == 0 ? 0 : FinancialLimits.MaxInput, report.TotalPayable);
            Assert.Equal(0, report.Supervisor);
            Assert.Equal(components.Count + 2, ReportLayout.Seller(Assert.Single(report.Sellers)).Count);
        }
    }

    private static MethodComponent Sale(string name, decimal multiplier, decimal supervisor) =>
        MethodComponent.Create(ComponentType.PeriodCommission, name) with
        { Commission = [new("Standard Tier", 100, 100, supervisor), new("Move upتر", 150, multiplier, supervisor)] };

    private static MethodComponent Product(string name, long reward) => MethodComponent.Create(ComponentType.ProductSales, name) with
        { Products = [new("پایه", 1, 100), new("Move upتر", 5, reward), new("برتر", 10, reward + (reward == FinancialLimits.MaxInput ? 0 : 1))] };

    private Task<long> AddSeller(long method, IReadOnlyList<ComponentStandard>? defaults = null, string code = "SYNTHETIC") =>
        Store.SaveSeller(new(0, "Seller آزمایشی", "", code, 10, SellerStatus.Active, method, new(100, 1, 101, 201))
        { ComponentDefaults = defaults });

    private Task<long> NewPeriod(string name)
    {
        var (year, month) = EnglishDates.YearMonth(Day);
        return Store.SavePeriod(new(0, year, month, name, Day, Day, ""));
    }

    private async Task RejectSql(string statement) => await Assert.ThrowsAsync<SqliteException>(() => Sql(statement));

    private async Task<object?> Sql(string statement)
    {
        await using var connection = new SqliteConnection($"Data Source={location.FilePath};Foreign Keys=True;Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = statement;
        return await command.ExecuteScalarAsync();
    }
}
