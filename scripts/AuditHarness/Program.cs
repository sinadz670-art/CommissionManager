using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Infrastructure;
using CommissionManager.Reporting;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length < 2) throw new ArgumentException("Specify mode and scratch root.");
        if (args[0] == "desktop") RunDesktop(args);
        else if (args[0] == "crash") CrashWriter(args[1]);
        else if (args[0] == "preferences") VerifyPreferences(args[1]);
        else if (args[0] == "initialize") new LocalStorage(new DatabaseLocation(args[1])).Initialize().GetAwaiter().GetResult();
        else if (args[0] == "restore") Restore(args[1], args[2]).GetAwaiter().GetResult();
        else Benchmark(args[1], args[2]).GetAwaiter().GetResult();
    }

    private static async Task Restore(string scratch, string backup)
    {
        var storage = new LocalStorage(new DatabaseLocation(scratch));
        await storage.Initialize();
        await storage.Restore(backup);
    }

    private static void VerifyPreferences(string scratch)
    {
        var location = new DatabaseLocation(Path.Combine(scratch, "preferences-test"));
        Directory.CreateDirectory(location.Settings);
        var path = Path.Combine(location.Settings, "settings.json");
        foreach (var invalid in new CommissionManager.App.Preferences[]
        {
            new((CommissionManager.App.DisplayTheme)99, true, location.Backups, 30),
            new(CommissionManager.App.DisplayTheme.Dark, true, location.Backups, 0),
            new(CommissionManager.App.DisplayTheme.Light, true, "relative/path", 30)
        })
        {
            File.WriteAllText(path, JsonSerializer.Serialize(invalid));
            var store = new CommissionManager.App.PreferencesStore(location);
            bool rejected = false;
            try { store.Load(); }
            catch (InvalidDataException) { rejected = true; }
            if (!rejected || store.Current.Retention != 30 || store.Current.BackupFolder != location.Backups)
                throw new InvalidOperationException("Invalid preferences replaced defaults.");
        }
        Console.WriteLine("Rejected invalid theme, retention and relative folder; defaults preserved in all three cases.");
    }

    private static void CrashWriter(string path)
    {
        using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        c.Open();
        using var tx = c.BeginTransaction();
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "UPDATE Sellers SET Name = 'UNCOMMITTED' WHERE Id = 1";
        cmd.ExecuteNonQuery();
        Console.WriteLine("uncommitted write ready");
        Console.Out.Flush();
        Thread.Sleep(Timeout.Infinite);
    }

    private static async Task Benchmark(string scratch, string output)
    {
        Directory.CreateDirectory(output);
        Directory.CreateDirectory(scratch);
        var measures = new List<object>();
        bool dynamic = Environment.GetEnvironmentVariable("COMMISSIONMANAGER_BENCH_COMPONENTS") == "1";
        foreach (int count in new[] { 20, 100, 500 })
        {
            var root = Path.Combine(scratch, count.ToString());
            if (Directory.Exists(root)) throw new IOException("Set a fresh scratch location.");
            var location = new DatabaseLocation(root);
            var storage = new LocalStorage(location);
            var engine = ApprovedRules.CreateEngine();
            var store = new CommissionStore(location, engine);
            using var process = Process.GetCurrentProcess();
            async Task<T> Measure<T>(string operation, Func<Task<T>> action)
            {
                var startCpu = process.TotalProcessorTime;
                var watch = Stopwatch.StartNew();
                T result = await action();
                process.Refresh();
                measures.Add(new { count, operation, ms = Math.Round(watch.Elapsed.TotalMilliseconds, 2),
                    cpuMs = (process.TotalProcessorTime - startCpu).TotalMilliseconds,
                    workingBytes = process.WorkingSet64, peakWorkingBytes = process.PeakWorkingSet64 });
                Flush();
                return result;
            }
            void Flush() => File.WriteAllText(Path.Combine(output, "performance.json"),
                JsonSerializer.Serialize(measures, new JsonSerializerOptions { WriteIndented = true }));
            await storage.Initialize();
            var methods = new long[4];
            var componentStandards = new IReadOnlyList<ComponentStandard>?[4];
            for (int i = 0; i < 4; i++)
            {
                MethodRules rules = new([new("پایه", 70 + i, 50 + i, 20), new("Standard Tier", 100, 100, 30), new("برتر", 120 + i, 145 + i, 45)],
                    [new("Standard Tier", 2, 100), new("برتر", 4 + i, 250)], [new("Standard Tier", 1, 100), new("برتر", 3 + i, 140)]);
                if (dynamic)
                {
                    var sales = MethodComponent.Create(ComponentType.PeriodCommission) with { Commission = rules.Commission };
                    var retail = MethodComponent.Create(ComponentType.RetailRecruitmentReward) with { Recruitment = rules.Retail };
                    var wholesale = MethodComponent.Create(ComponentType.WholesaleRecruitmentReward) with { Recruitment = rules.Wholesale };
                    var products = Enumerable.Range(0, i + 1).Select(j => MethodComponent.Create(ComponentType.ProductSales, $"کالای آزمایشی {j + 1}") with
                    { Products = [new("پایه", 1, 5_000_000), new("برتر", 5, 8_000_000)] });
                    rules = MethodRules.Configured([sales, retail, wholesale, .. products]);
                    componentStandards[i] = [new(sales.Id, 1_000_000_000, 1 + i / 10m), new(retail.Id, Reward: 1_000_003),
                        new(wholesale.Id, Reward: 800_006)];
                }
                methods[i] = await store.SaveMethod(0, $"Method آزمایشی {i + 1}", rules);
            }
            for (int i = 0; i < count; i++)
                await store.SaveSeller(new(0, $"Seller آزمایشی {i + 1:000}", "آزمایشی", $"SIM-{i + 1:000}", 50 + i,
                    SellerStatus.Active, methods[i % 4], new(1_000_000_000 + i * 10000L, 1 + (i % 4) / 10m, 1_000_003, 800_006))
                    { ComponentDefaults = componentStandards[i % 4] });

            long last = 0;
            for (int month = 0; month < 60; month++)
            {
                DateOnly date = DateOnly.FromDateTime(new PersianCalendar().ToDateTime(1400 + month / 12, month % 12 + 1, 1, 0, 0, 0, 0));
                last = await AddPeriod(date, "الف");
                if (month >= 48 && month % 3 == 0) last = await AddPeriod(date.AddDays(10), "ب");
            }
            async Task<long> AddPeriod(DateOnly date, string cycle)
            {
                var (year, month) = EnglishDates.YearMonth(date);
                long id = await store.SavePeriod(new(0, year, month, $"طرح آزمایشی {year}/{month} {cycle}", date, date.AddDays(7), ""));
                await store.AddParticipants(id);
                return id;
            }

            await using (var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = location.FilePath, Pooling = false }.ToString()))
            {
                await c.OpenAsync();
                await using var cmd = c.CreateCommand();
                cmd.CommandText = """
                    UPDATE SellerPerformances SET Sales = 630000000 + ((SellerId * 79192861 + PeriodId * 11419071) % 800000000),
                    PeriodCustomers = 20 + SellerId % 40, Invoices = 10 + SellerId % 31,
                    RetailCount = SellerId % 9, WholesaleCount = (SellerId + PeriodId) % 6
                    """;
                await cmd.ExecuteNonQueryAsync();
                if (dynamic)
                {
                    cmd.CommandText = """
                        UPDATE PerformanceComponents AS a
                        SET Sales = CASE WHEN c.Type = 0 THEN p.Sales ELSE 0 END,
                            Quantity = CASE c.Type WHEN 0 THEN 0 WHEN 1 THEN p.RetailCount WHEN 2 THEN p.WholesaleCount
                                ELSE (a.PerformanceId + c.Position) % 10 END
                        FROM MethodComponents c JOIN SellerPerformances p
                        WHERE a.PerformanceId = p.Id AND a.VersionId = c.VersionId AND a.ComponentId = c.ComponentId
                        """;
                    await cmd.ExecuteNonQueryAsync();
                }
            }

            var periods = await Measure("period list", () => store.Periods());
            var first = periods.Last().Id;
            await store.FinalizePeriod(first);
            var draft = await Measure("draft load plus calculation", () => store.Report(last));
            if (dynamic)
                await Measure("component engine only", () => Task.FromResult(draft.Sellers.Select(r =>
                    engine.CalculateComponents(r.Components!.Select(x => x.Assignment).ToArray())).ToArray()));
            else
                await Measure("engine only", () => Task.FromResult(draft.Sellers.Select(r =>
                    engine.Calculate(r.Rules, r.Seller.Standard, r.Seller.Input)).ToArray()));
            await Measure("finalization", async () => { await store.FinalizePeriod(last); return true; });
            var result = await Measure("finalized report", () => store.Report(last));
            await Measure("seller history", () => store.CompareSeller(1));
            await Measure("Excel export", () => Task.Run(() =>
            {
                new SellerWorkbook().Save(result.Sellers[0], Path.Combine(output, $"seller-{count}.xlsx"));
                return true;
            }));
            var backup = await Measure("backup", () => storage.Backup(location.Backups));
            long original = (await store.Periods()).Count;
            await store.RevisePeriod(last, "آزمون بازیابی");
            await Measure("restore", async () => { await storage.Restore(backup); return true; });
            if ((await store.Periods()).Count != original || (await store.Report(last)).TotalPayable != result.TotalPayable)
                throw new InvalidDataException("Restored dataset differs.");
            var info = await storage.Information();
            measures.Add(new { count, operation = "dataset", periods = original, performanceRows = original * count, bytes = info.Bytes,
                finalized = 2, totalPayable = result.TotalPayable, dynamicComponents = dynamic });
            Flush();
        }
    }
}
