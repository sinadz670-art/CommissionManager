using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CommissionManager.App;
using CommissionManager.Domain;
using CommunityToolkit.Mvvm.Input;
using Wpf.Ui.Appearance;
using Button = Wpf.Ui.Controls.Button;

internal static partial class Program
{
    internal static async Task VerifyEnglishDesktop(Application app, string profile, string output, bool reopen)
    {
        Directory.CreateDirectory(output);
        string screenshots = Path.Combine(output, "screenshots");
        Directory.CreateDirectory(screenshots);
        string password = Environment.GetEnvironmentVariable("CMEN_SYNTHETIC_PASSWORD") ?? throw new InvalidOperationException("Missing synthetic password.");
        if (!reopen)
        {
            var setup = await Until(() => app.Windows.Cast<Window>().FirstOrDefault(x => x.Title == "Set up Commission Manager International"));
            await Layout(setup);
            Require(setup.FlowDirection == FlowDirection.LeftToRight, "Setup dialog is not left to right.");
            var currencies = Elements(setup).OfType<ComboBox>().Single(c => c.Items.Count > 100);
            Require(currencies.SelectedItem is CurrencyDefinition { Code: "USD", Decimals: 2 }, "USD is not initially suggested.");
            Save(setup, Path.Combine(screenshots, "first-launch-currency.png"));
            currencies.SelectedItem = currencies.Items.Cast<CurrencyDefinition>().Single(x => x.Code == "EUR");
            foreach (var box in Elements(setup).OfType<PasswordBox>()) box.Password = password;
            Click(setup, "Continue");
        }

        var window = await Until(() => app.MainWindow as MainWindow);
        var vm = (WorkspaceViewModel)window.DataContext;
        while (vm.Busy) await Task.Delay(30);
        await Layout(window);
        var nav = Elements(window).OfType<StackPanel>().Single(x => x.Name == "Nav");
        var body = Elements(window).OfType<ContentPresenter>().Single(x => x.Name == "Body");
        var navPosition = nav.TranslatePoint(new Point(0, 0), window);
        var contentPosition = body.TranslatePoint(new Point(0, 0), window);
        Require(navPosition.X < contentPosition.X && nav.FlowDirection == FlowDirection.LeftToRight, "Sidebar is not on the left.");
        if (reopen)
        {
            Require(vm.Currencies.Default?.Code == "USD", "Default currency did not persist after restart.");
            var historical = (await vm.Store.Periods()).Single(x => x.Campaign == "Synthetic European period");
            Require(historical.Currency.Code == "EUR" && historical.Status == PeriodStatus.Finalized, "Historical currency or state changed.");
            Require((await vm.Store.Report(historical.Id)).TotalPayable == 16626m, "Historical EUR total changed after restart.");
            await Navigate(Key.D5);
            Capture("reopened-seller-report");
            window.Width = 950;
            window.Height = 620;
            await Layout(window);
            Capture("compact-seller-report");
            File.WriteAllText(Path.Combine(output, "desktop-reopened.txt"), "Published WPF process restarted on the isolated desktop. USD remained the new default and the finalized EUR payout was unchanged.");
            return;
        }

        Require(vm.Currencies.Default?.Code == "EUR", "The selected first-run currency was not saved.");
        Require((await vm.Store.Periods()).Count == 0, "The International profile was not empty.");
        var currency = vm.Currencies.Default!;
        var sales = MethodComponent.Create(ComponentType.PeriodCommission, "Primary sales") with
            { Commission = [new(FinancialLimits.Standard, 100, 100, 30)] };
        var retail = MethodComponent.Create(ComponentType.RetailRecruitmentReward) with
            { Recruitment = [new(FinancialLimits.Standard, 1, 100), new("Recruitment Plus", 3, 150)] };
        var product = MethodComponent.Create(ComponentType.ProductSales, "Product A rewards") with
            { Products = [new("Five units", 5, 125), new("Ten units", 10, 900)] };
        long method = await vm.Store.SaveMethod(0, "Synthetic European method", MethodRules.Configured([sales, retail, product]), currency: currency);
        await vm.Store.SaveSeller(new(0, "Synthetic seller", "Équipe", "SYN-EN-001", 12, SellerStatus.Active, method, new(1, 0, 0, 0))
        { ComponentDefaults = [new(sales.Id, 100, 10), new(retail.Id, Reward: 101)] });
        long period = await vm.Store.SavePeriod(new(0, 2026, 12, "Synthetic European period", new(2026, 12, 9), new(2026, 12, 12), "")
        { Currency = currency });
        await vm.Store.AddParticipants(period);
        await Navigate(Key.D4);
        var grid = Elements(window).OfType<DataGrid>().Single();
        grid.SelectedIndex = 0;
        await Command(window, "Edit performance");
        await Layout(window);
        var amount = Box(window, "Sales amount (EUR)");
        amount.Text = "1257.55";
        Require(amount.Text == "1,257.55", "Sales input did not group English digits.");
        Box(window, "Retailers recruited or reactivated").Text = "3";
        Box(window, "Units sold").Text = "6";
        var locked = Elements(window).OfType<TextBox>().Where(x => x.IsVisible && x.IsReadOnly).ToArray();
        Require(locked.Length == 4 && locked.All(x => !x.IsTabStop), "Assigned fields are not protected.");
        Capture("period-performance");
        await Command(window, "Save performance");
        var draft = await vm.Store.Report(period);
        Require(draft.Benefits == 12853m && draft.Supervisor == 3773m, "The EUR calculation differs from the independent expectation.");
        await WithNativeDialog(() => Command(window, "Finalize Period"));

        ApplicationThemeManager.Apply(ApplicationTheme.Light);
        await Navigate(Key.D1);
        await Layout(window);
        Capture("dashboard-light");
        await Unlock();
        Capture("base-settings-light");
        await Navigate(Key.D3);
        Capture("seller-settings-light");
        await Navigate(Key.D5);
        ApplicationThemeManager.Apply(ApplicationTheme.Dark);
        await Layout(window);
        Capture("seller-report-dark");

        await WithNativeDialog(() => Command(window, "Export to Excel"), destination: Path.Combine(output, "synthetic-seller-EUR.xlsx"));
        await Navigate(Key.D6);
        Capture("supervisor-report-dark");
        await WithNativeDialog(() => Command(window, "Export to Excel"), destination: Path.Combine(output, "synthetic-supervisor-EUR.xlsx"));
        await Navigate(Key.D7);
        Capture("history-dark");
        await Navigate(Key.D8);
        Capture("currency-settings-dark");
        var custom = Elements(window).OfType<CheckBox>().Single(x => Equals(x.Content, "Use a custom currency"));
        custom.IsChecked = true;
        await Layout(window);
        Box(window, "Currency code").Text = "TOK";
        Box(window, "Currency name").Text = "Synthetic tokens";
        Box(window, "Currency symbol").Text = "T";
        Box(window, "Decimal places").Text = "4";
        Capture("custom-currency-dark");
        await Command(window, "Save default currency");
        Require(vm.Currencies.Default is { Code: "TOK", Decimals: 4 }, "The custom currency was not saved.");
        await Layout(window);
        var picker = Elements(window).OfType<ComboBox>().Single(x => x.Items.Count > 100);
        picker.SelectedItem = picker.Items.Cast<CurrencyDefinition>().Single(x => x.Code == "USD");
        await Command(window, "Save default currency");
        Require(vm.Currencies.Default?.Code == "USD", "The currency settings did not save USD.");
        Require((await vm.Store.Report(period)).Period.Currency.Code == "EUR", "Changing default altered a previous period.");
        string backup = await vm.Storage.Backup(Path.Combine(profile, "Backups"));
        await vm.Storage.Restore(backup);
        Require((await vm.Store.Report(period)).TotalPayable == 16626m, "Restore changed historical payouts.");
        File.WriteAllText(Path.Combine(output, "desktop-tested.txt"),
            "Tested the self-contained WPF process on a separate Win32 desktop without switching to it. Setup suggested USD and accepted EUR. " +
            "Verified LTR navigation, English page labels, grouped number entry, read-only participation fields, light and dark themes, custom currency setup, payout calculations, both exported workbooks, " +
            "default USD change and preservation of the finalized EUR record, and backup/restore. Finalization and both Excel exports used native Windows dialogs. Backup/restore invoked the same application services as the UI.");

        async Task Navigate(Key key)
        {
            var binding = window.InputBindings.OfType<KeyBinding>().Single(x => x.Key == key && x.Modifiers == ModifierKeys.Alt);
            await ((IAsyncRelayCommand)binding.Command).ExecuteAsync(null);
            await Layout(window);
        }

        async Task Unlock()
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
            timer.Tick += (_, _) =>
            {
                var dialog = app.Windows.Cast<Window>().FirstOrDefault(x => x.Title == "Unlock Base Settings");
                if (dialog is null) return;
                timer.Stop();
                Elements(dialog).OfType<PasswordBox>().Single().Password = password;
                Click(dialog, "Unlock");
            };
            timer.Start();
            try { await Navigate(Key.D2); }
            finally { timer.Stop(); }
            Require(vm.Title == "Base Settings", "Base Settings did not unlock.");
        }

        void Capture(string name)
        {
            var labels = Elements(window).OfType<TextBlock>().Where(x => x.IsVisible).Select(x => x.Text);
            Require(!labels.Any(x => Regex.IsMatch(x, "[\\u0600-\\u06ff]")), $"Non-English interface text is visible in {vm.Title}.");
            Save((FrameworkElement)window.Content, Path.Combine(screenshots, name + ".png"));
        }
    }

    private static async Task<T> Until<T>(Func<T?> find) where T : class
    {
        for (int i = 0; i < 300; i++)
        {
            if (find() is { } result && (result is not Window window || window.IsLoaded)) return result;
            await Task.Delay(40);
        }
        throw new InvalidOperationException("Expected WPF window did not open.");
    }

    private static Task Layout(Window w) => w.Dispatcher.InvokeAsync(w.UpdateLayout, DispatcherPriority.ContextIdle).Task;
    private static TextBox Box(DependencyObject root, string name) => Elements(root).OfType<TextBox>()
        .Single(x => x.IsVisible && AutomationProperties.GetName(x) == name);
    private static Task Command(DependencyObject root, string label) => ((IAsyncRelayCommand)Elements(root).OfType<Button>()
        .Single(x => x.IsVisible && Equals(x.Content, label)).Command).ExecuteAsync(null);
    private static IEnumerable<DependencyObject> Elements(DependencyObject visual)
    {
        yield return visual;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(visual); i++)
            foreach (var child in Elements(VisualTreeHelper.GetChild(visual, i))) yield return child;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
