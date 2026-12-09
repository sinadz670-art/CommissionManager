using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CommissionManager.App;
using CommissionManager.Domain;

internal static partial class Program
{
    internal static async Task VerifyPeriodSettings(MainWindow window, WorkspaceViewModel vm, string output,
        string mode, Func<Task> navigate, Func<string, Task> invoke, Func<Task> layout)
    {
        var assigned = new StandardValues(1_234_567_890, 1.25m, 1_600_000, 2_500_000);
        var edited = new PerformanceInput(1_250_000_040, 30, 25, 4, 3);
        long period;
        if (mode == "period-reopen")
            period = (await vm.Store.Periods()).Single().Id;
        else
        {
            long method = await vm.Store.SaveMethod(0, "Method آزمایشی", new(
                [new(FinancialLimits.Standard, 100, 100, 30)],
                [new(FinancialLimits.Standard, 2, 100)],
                [new(FinancialLimits.Standard, 3, 100)]));
            await vm.Store.SaveSeller(new(0, "Seller آزمایشی", "", "FIXTURE", 32, SellerStatus.Active, method, assigned));
            var start = new DateOnly(2026, 12, 7);
            var (year, month) = EnglishDates.YearMonth(start);
            period = await vm.Store.SavePeriod(new(0, year, month, "طرح آزمایشی", start, start.AddDays(2), ""));
            await vm.Store.AddParticipants(period);
        }

        var timer = Stopwatch.StartNew();
        await navigate();
        await layout();
        Descendants(window).OfType<DataGrid>().Single().SelectedIndex = 0;
        await invoke("Edit performance");
        await layout();
        double editorMs = timer.Elapsed.TotalMilliseconds;
        var fields = new[]
        {
            Field("Assigned method version"), Field("Assigned sales target"), Field("Assigned commission rate"),
            Field("Standard retail recruitment reward (Iranian Rial)"), Field("Standard wholesale recruitment reward (Iranian Rial)")
        };
        var performance = new[]
        {
            Field("Sales amount"), Field("Number of period customers"), Field("Number of final invoices"),
            Field("Retailers recruited or reactivated"), Field("Wholesalers recruited or reactivated")
        };
        Require(fields.All(f => f.IsReadOnly && !f.IsTabStop && f.Focusable), "Protected values must be copyable and skipped by Tab.");
        Require(performance.All(f => !f.IsReadOnly && f.IsTabStop), "All performance inputs must be keyboard editable.");
        Require(fields[0].Text == "Method آزمایشی · Version 1" && fields[1].Text == EnglishDates.Number(assigned.SalesTarget)
            && fields[2].Text == EnglishDates.Number(assigned.Rate) && fields[3].Text == EnglishDates.Number(assigned.RetailReward)
            && fields[4].Text == EnglishDates.Number(assigned.WholesaleReward), "Displayed assigned values differ from participation settings.");
        Require(!vm.Dirty, "Opening the performance editor marked it dirty.");
        fields[0].BringIntoView();
        await layout();
        if (mode == "period-interactive") return;
        var original = (await vm.Store.Participants(period)).Single();
        if (mode == "period-reopen")
        {
            Require(original.Standard == assigned && original.Input == edited, "Values differ after restarting the published app.");
            File.WriteAllText(Path.Combine(output, "published-restart.txt"), "Exact assigned and edited values were read back after a full process restart.");
            return;
        }

        var previousClipboard = Clipboard.GetDataObject();
        try
        {
            foreach (var field in fields)
            {
                var previous = field.Text;
                field.SelectAll();
                Clipboard.SetText("42");
                Require(!ApplicationCommands.Paste.CanExecute(null, field), "A protected field allowed the Paste command.");
                Require(!ApplicationCommands.Cut.CanExecute(null, field), "A protected field allowed the Cut command.");
                Require(!ApplicationCommands.Delete.CanExecute(null, field), "A protected field allowed the Delete command.");
                field.RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice,
                    new TextComposition(InputManager.Current, field, "9")) { RoutedEvent = TextCompositionManager.TextInputEvent });
                Require(field.Text == previous, "A protected value changed through a text-input or editing command.");
                field.SelectAll();
                field.Copy();
                Require(Clipboard.GetText() == previous, "Could not copy the displayed value.");
                field.Select(0, 0);
            }
        }
        finally
        {
            if (previousClipboard is null) Clipboard.Clear();
            else Clipboard.SetDataObject(previousClipboard, true);
        }
        Require(!vm.Dirty, "Read-only interactions marked the editor dirty.");
        var seller = (await vm.Store.Sellers()).Single();
        await vm.Store.SaveSeller(seller with { Standard = new(4_000_000_000, 2, 4_000_000, 5_000_000) });
        long[] values = [edited.Sales, edited.Customers, edited.Invoices, edited.RetailCount, edited.WholesaleCount];
        for (int i = 0; i < performance.Length; i++)
            performance[i].SetCurrentValue(TextBox.TextProperty, EnglishDates.Number(values[i]));
        timer.Restart();
        await invoke("Save performance");
        await layout();
        double saveMs = timer.Elapsed.TotalMilliseconds;
        Require((await vm.Store.Participants(period)).Single() == original with { Input = edited }, "Saving changed the assigned settings or lost performance input.");
        timer.Restart();
        var report = (await vm.Store.Report(period)).Sellers.Single();
        double reportMs = timer.Elapsed.TotalMilliseconds;
        Require(report.Calculation.Commission == 15_625_001m && report.Calculation.Benefits == 19_725_001m &&
            report.Calculation.Supervisor == 4_687_500m, "Report differs from the independently calculated whole-Rial values.");
        timer.Restart();
        vm.Workbook.Save(report, Path.Combine(output, "assigned-period-synthetic.xlsx"));
        double exportMs = timer.Elapsed.TotalMilliseconds;
        Descendants(window).OfType<Wpf.Ui.Controls.Button>()
            .Single(button => Equals(button.Content, "Save performance")).BringIntoView();
        await layout();
        string screenshots = Path.Combine(output, "screenshots");
        Directory.CreateDirectory(screenshots);
        Save((FrameworkElement)window.Content, Path.Combine(screenshots, "period-assigned-settings.png"));
        File.WriteAllText(Path.Combine(output, "published-period-settings.txt"),
            "Verified five copyable protected fields, rejected text entry/deletion/paste, five editable inputs, changed seller defaults, saved performance, and checked expected Rial totals in the actual self-contained app.");
        File.WriteAllText(Path.Combine(output, "period-timings.json"), JsonSerializer.Serialize(new
        {
            Fixture = "One synthetic participation in a fresh self-contained Windows process",
            Method = "One Stopwatch measurement in milliseconds. Editor and save include WPF layout.",
            EditorMs = editorMs, SaveMs = saveMs, ReportMs = reportMs, FirstXlsxWriteMs = exportMs
        }, new JsonSerializerOptions { WriteIndented = true }));

        TextBox Field(string label) => Descendants(window).OfType<TextBox>().Single(box => AutomationProperties.GetName(box) == label);
        static IEnumerable<DependencyObject> Descendants(DependencyObject visual)
        {
            yield return visual;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(visual); i++)
                foreach (var child in Descendants(VisualTreeHelper.GetChild(visual, i))) yield return child;
        }
        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
