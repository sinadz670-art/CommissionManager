using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using CommissionManager.App;
using CommissionManager.Domain;

internal static partial class Program
{
    internal static async Task VerifySellerDefaults(MainWindow window, WorkspaceViewModel vm, string output,
        bool reopen, Func<Key, Task> navigate, Func<Task> layout)
    {
        Directory.CreateDirectory(output);
        const string productLabelKey = "StandardProductRewardAmount";
#if INTERNATIONAL_EDITION
        var currency = vm.Currencies.Default!;
        string unit = currency.Code;
#else
        string unit = "ریال";
#endif
        string productLabel = string.Format(EditionText.Get(productLabelKey), unit);
        string salesLabel = string.Format(EditionText.Get("DefaultStandardSales"), unit);
        string rewardLabel = string.Format(EditionText.Get("DefaultStandardReward"), unit);
        window.Height = 980;
        bool zero = Environment.GetEnvironmentVariable("CM_AUDIT_ZERO_SHARES") == "1";
        decimal expectedTotal = zero ? 0m : 4293m;
        string rateLabel = EditionText.Get("ComponentSupervisorRate");
        void CheckRates(bool locked, params int[] expected)
        {
            for (int i = 0; i < expected.Length; i++)
            {
                var field = Box(window, rateLabel, i);
                Assert(field.IsReadOnly == locked && (!locked || !field.IsTabStop) &&
                    NumericInput.TryParse(field.Text, out decimal percent) && percent == (zero ? 0 : expected[i]),
                    $"Unexpected rate or lock at {i}: {field.Text}");
            }
        }

        if (!reopen)
        {
            var methods = await vm.Store.Methods();
            Assert(methods.Count == 0, "The seller audit requires an empty synthetic profile.");
            await SeedMethod("A — Recruitment", [Sale("A sales", 20000), Recruitment(ComponentType.RetailRecruitmentReward, 200), Recruitment(ComponentType.WholesaleRecruitmentReward, 500)]);
            await SeedMethod("B — Products", [Sale("B sales", 30000), Product("Cedar Product", 10100), Product("Maple Product", 20200), Product("Pine Product", 30300)]);
            await SeedMethod("C — Sales only", [Sale("C sales", 40000)]);
            long methodId = await SeedMethod("D — Regional", [Sale("Direct", 30000),
                Recruitment(ComponentType.RetailRecruitmentReward, 250), Recruitment(ComponentType.WholesaleRecruitmentReward, 500),
                Product("South", 1200), Product("East", 1800), Product("West", 2100), Product("Central", 3600), Product("Coastal", 5500)]);
            typeof(MainWindow).GetField("methodId", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(window, methodId);
#if INTERNATIONAL_EDITION
            string title = "Unlock Base Settings";
#else
            string title = "دسترسی به تنظیمات پایه";
#endif
            await ShowDialog(() => navigate(Key.D2), title, dialog =>
            {
                Visuals(dialog).OfType<PasswordBox>().Single().Password = SyntheticPassword;
                Click(dialog, EditionText.Get("Unlock"));
            });
            await layout();
            await ExerciseCards(methodId);
            async Task ExerciseCards(long id)
            {
                Expander[] Cards() => Visuals(window).OfType<Expander>().Where(x => x.Tag is StackPanel).ToArray();
                var jump = Visuals(window).OfType<ComboBox>().Single(x => AutomationProperties.GetName(x) == EditionText.Get("JumpCard"));
                var page = Visuals(window).OfType<ScrollViewer>().Single(x => x.GetType().Name == "PageScrollViewer");
                Task Manage(Expander card, string key) => Press(Visuals(card).OfType<Wpf.Ui.Controls.Button>()
                    .Single(x => AutomationProperties.GetAutomationId(x) == key && x.ToolTip?.ToString() == AutomationProperties.GetName(x)));
                Assert(Cards().Length == 8 && jump.Items.Count == 9, "Initial card count");
                await Press(window, EditionText.Get("OpenCards"));
                await layout();
                Assert(Cards().All(c => c.IsExpanded), "Expand all");
                jump.SelectedIndex = 6;
                await layout();
                var sixth = Cards()[5];
                Assert(page.VerticalOffset > 0 && Math.Abs(sixth.TranslatePoint(new Point(), page).Y) < 12, "Jump target");
                double y = page.VerticalOffset;
                Box(sixth, EditionText.Get("ComponentDisplayName")).Text = "North";
                await layout();
                Assert(Math.Abs(page.VerticalOffset-y)<2 && jump.Items[6].ToString()!.Contains("North"), "Edit position");
                await Manage(sixth,"DuplicateComponent");
                await layout();
                var copy = Cards()[6];
                Assert(Cards().Length == 9 && copy.IsExpanded && Math.Abs(copy.TranslatePoint(new Point(),page).Y)<12, "Duplicate visibility");
                await Manage(copy, "MoveComponentUp");
                await layout();
                Assert(Cards()[5]==copy && Math.Abs(copy.TranslatePoint(new Point(),page).Y)<12, "Move up and anchor");
                await Manage(copy, "MoveComponentDown");
                await layout();
                Assert(Cards()[6]==copy, "Move down");
                await WithNativeDialog(() => Manage(copy,"DeleteComponent"));
                await layout();
                Assert(Cards().Length==8 && jump.Items.Count==9, "Delete duplicate");
                await Press(window, EditionText.Get("AddComponent"));
                await layout();
                var added=Cards().Last();
                Assert(Cards().Length==9 && added.IsExpanded && added.TranslatePoint(new Point(),page).Y < page.ViewportHeight, "New component");
                await WithNativeDialog(() => Manage(added,"DeleteComponent"));
                await layout();
                await Press(window,EditionText.Get("CloseCards"));
                await layout();
                Assert(Cards().All(c=>!c.IsExpanded), "Collapse all");
                page.ScrollToTop();
                await layout();
                Capture("eight-collapsed");
                jump.SelectedIndex=6;
                await layout();
                Assert(sixth.IsExpanded && Cards().Count(c=>c.IsExpanded)==1, "Open one");
                var grid=Visuals(sixth).OfType<DataGrid>().Single();
                await Press(sixth,EditionText.Get("AddTier"));
                await layout();
                Edit(grid,2,0,"Volume");
                Edit(grid,2,1,"15");
                Edit(grid,2,2,"175.25");
                grid.CurrentCell=new DataGridCellInfo(grid.Items[2],grid.Columns[1]);
                grid.Focus();
                Assert(grid.BeginEdit(),"Begin keyboard edit");
                ((TextBox)grid.Columns[1].GetCellContent(grid.Items[2])!).Focus();
                await layout();
                RouteTab(grid,false);
                Assert(grid.CurrentCell.Column==grid.Columns[2],"Tab");
                RouteTab(grid,true);
                Assert(grid.CurrentCell.Column==grid.Columns[1],"Shift+Tab");
                grid.CommitEdit(DataGridEditingUnit.Cell,true);
                grid.CommitEdit(DataGridEditingUnit.Row,true);
                await Press(window,EditionText.Get("SaveMethodVersion"));
                await layout();
                var saved=(await vm.Store.Method(id)).Rules.Components!;
                Assert(saved.Count==8 && saved[5].DisplayName=="North" && saved[5].Recruitment.Last().Multiplier==175.25m
                    && saved.All(x=>x.SupervisorPercent==0), "Saved tier and zeros");
                Assert(Cards()[5].IsExpanded && Cards().Count(x => x.IsExpanded)==1,"Save expansion state");
                var picker=Visuals(window).OfType<ComboBox>().Single(x=>AutomationProperties.GetName(x)==EditionText.Get("JumpCard"));
                picker.SelectedIndex=6;
                await layout();
                var sizes=new List<string>();
                foreach(var theme in new[]{Wpf.Ui.Appearance.ApplicationTheme.Light,Wpf.Ui.Appearance.ApplicationTheme.Dark})
                {
                    Wpf.Ui.Appearance.ApplicationThemeManager.Apply(theme);
                    foreach(var (w,h) in new[]{(1366,768),(1600,900),(1920,1080),(2560,1440)})
                    foreach(double scale in new[]{1d,1.25d,1.5d})
                    {
                        window.MaxHeight = 1800;
                        window.Width=Math.Floor(w/scale);
                        window.Height=Math.Floor(h/scale);
                        await Task.Delay(55);
                        await layout();
                        picker.SelectedIndex=6;
                        await layout();
                        var view=Visuals(window).OfType<ScrollViewer>().Single(x=>x.GetType().Name=="PageScrollViewer");
                        var client = (FrameworkElement)window.Content;
                        var original = client.RenderSize;
                        var requested = new Size(Math.Floor(w/scale), Math.Floor(h/scale));
                        var margin = client.Margin;
                        client.Margin = new Thickness(0,0,original.Width-requested.Width,original.Height-requested.Height);
                        client.Width = requested.Width; client.Height = requested.Height;
                        client.Measure(original);
                        client.Arrange(new Rect(original));
                        client.UpdateLayout();
                        Assert(Math.Abs(client.ActualHeight-requested.Height)<2, $"Unexpected content height {client.ActualHeight} vs {requested.Height}");
                        var title = Visuals(Cards()[5]).OfType<TextBlock>().First(x=>x.Text=="North");
                        var ink = ((System.Windows.Media.SolidColorBrush)title.Foreground).Color;
                        Assert(theme == Wpf.Ui.Appearance.ApplicationTheme.Dark ? ink.R > 155 : ink.R < 120,"Card title contrast");
                        var top=Cards()[5].TranslatePoint(new Point(), view).Y;
                        Assert(view.ViewportHeight>95 && top<view.ViewportHeight && view.ScrollableWidth<1, "Unreachable editor");
                        Assert(Visuals(window).OfType<TextBox>().Where(x=>x.IsVisible).All(x=>x.ActualWidth>=75), "Clipped input");
                        sizes.Add($"{theme} {w}x{h} / {scale}  client DIP {client.ActualWidth}x{client.ActualHeight}  scrollable {view.ScrollableHeight}");
                        if(scale==1 || w==1366) Save(client, Path.Combine(output, $"cards-{theme}-{w}-{scale:0.00}.png"));
                        client.Margin = margin; client.Width = double.NaN; client.Height = double.NaN;
                        client.Measure(original);
                        client.Arrange(new Rect(original));
                        client.UpdateLayout();
                    }
                }
                File.WriteAllLines(Path.Combine(output,"card-checks.txt"),sizes);
                window.Width=1310;
                window.Height=980;
                var tab=Visuals(window).OfType<TabControl>().Single();
                tab.SelectedItem=tab.Items.Cast<TabItem>().Single(x=>x.Header.ToString()!.StartsWith("B "));
                await layout();
                for(int i=0;i<150 && vm.Busy;i++) await Task.Delay(50);
                await layout();
            }
            CheckRates(false, 0, 0, 0, 0);
            Box(window, rateLabel, 1).Text = zero ? "0" : "10";
            Box(window, rateLabel, 2).Text = zero ? "0" : "50";
            Box(window, rateLabel, 3).Text = zero ? "0" : "25";
            await Press(window, EditionText.Get("SaveMethodVersion"));
            await layout();
            CheckRates(false, 0, 10, 50, 25);
            Capture("method-rates");
        }
        await navigate(Key.D3);
        await layout();
        if (reopen)
        {
            var table = Visuals(window).OfType<DataGrid>().Single();
            table.SelectedIndex = 0;
            await Press(window, EditionText.Get("OpenSeller"));
            await layout();
            CheckB(new long[] { 10100, 45500, 30300 });
            Assert(Box(window, EditionText.Get("SellerName"), 0).Text == "Synthetic seller updated", "The saved profile name changed.");
            CheckRates(false, 0, 10, 0, 25);
            var regional=(await vm.Store.Methods()).Single(x=>x.Name.StartsWith("D "));
            var reopened=(await vm.Store.Method(regional.Id)).Rules.Components!;
            Assert(reopened.Count==8 && reopened[5].Recruitment.Last().Multiplier==175.25m,"Eight-component restart");
            var persistedPeriod = (await vm.Store.Periods()).Single();
            Assert((await vm.Store.Report(persistedPeriod.Id)).Supervisor == expectedTotal, "Supervisor snapshot changed after restart.");
            Capture("seller-reopened");
            File.WriteAllText(Path.Combine(output, "seller-reopened.ok"), "The persisted seller override and other product defaults survived an application restart.");
            return;
        }

        var options = (await vm.Store.Methods()).ToDictionary(x => x.Name[0], x => x.Id);
        var selector = Visuals(window).OfType<ComboBox>().Single(x => x.SelectedValue is long);
        selector.SelectedValue = options['A'];
        await layout();
        Assert(RecruitmentInputs() == 2 && Products().Length == 0, "Method A did not display exactly two recruitment inputs.");
        Assert(Amount(Box(window, salesLabel, 0).Text) == 20000, "Method A sales default did not load.");
        Assert(Amount(Box(window, rewardLabel, 0).Text) == 200 && Amount(Box(window, rewardLabel, 1).Text) == 500,
            "Method A recruitment defaults did not load.");

        selector.SelectedValue = options['C'];
        await layout();
        Assert(RecruitmentInputs() == 0 && Products().Length == 0 && Amount(Box(window, salesLabel, 0).Text) == 40000,
            "Method C showed irrelevant components or the wrong sales default.");
        Capture("sales-only-method");

        selector.SelectedValue = options['B'];
        await layout();
        CheckB(new long[] { 10100, 20200, 30300 });
        Capture("three-products-new-seller");
        Box(window, EditionText.Get("SellerName"), 0).Text = "Synthetic seller";
        Box(window, EditionText.Get("SellerCode"), 0).Text = "AUDIT-121";
        Products()[1].Text = Input(45500);
        await WithNativeDialog(() => { selector.SelectedValue = options['C']; return Task.CompletedTask; }, accept: false);
        Assert((long)selector.SelectedValue == options['B'], "Cancel did not preserve the selected method.");
        CheckB(new long[] { 10100, 45500, 30300 });
        await WithNativeDialog(() => { selector.SelectedValue = options['C']; return Task.CompletedTask; });
        Assert(Products().Length == 0, "The accepted switch did not discard the previous method's fields.");
        Assert(Box(window, EditionText.Get("SellerName"), 0).Text == "Synthetic seller", "Switching methods lost unrelated seller fields.");

        selector.SelectedValue = options['B'];
        await layout();
        CheckB(new long[] { 10100, 20200, 30300 });
        Products()[1].Text = Input(45500);
        CheckRates(false, 0, 10, 50, 25);
        Box(window, rateLabel, 2).Text = "0";
        await Press(window, EditionText.Get("SaveSeller"));
        await layout();
        CheckB(new long[] { 10100, 45500, 30300 });
        Box(window, EditionText.Get("SellerName"), 0).Text = "Synthetic seller updated";
        await Press(window, EditionText.Get("SaveSeller"));
        await layout();
        var seller = (await vm.Store.Sellers()).Single();
        Assert(seller.Name == "Synthetic seller updated" && seller.ComponentDefaults!.Count == 1 &&
            seller.ComponentDefaults.Single().Reward == 45500, "Saving the edited seller did not preserve only the explicit override.");
        CheckRates(false, 0, 10, 0, 25);
        Box(window, rateLabel, 2).BringIntoView();
        await layout();
        Capture("three-products-saved-override");
        var day = new DateOnly(2026, 12, 13);
        var (year, month) = EditionDates.YearMonth(day);
        var period = new PeriodDetails(0, year, month, "Rate test", day, day, "");
#if INTERNATIONAL_EDITION
        period = period with { Currency = currency };
#endif
        long pid = await vm.Store.SavePeriod(period);
        await vm.Store.AddParticipants(pid, [seller.Id]);
        await navigate(Key.D4);
        await layout();
        Visuals(window).OfType<DataGrid>().Single().SelectedIndex = 0;
        await Press(window, EditionText.Get("EditPerformance"));
        await layout();
        CheckRates(true, 0, 10, 0, 25);
        for (int i = 0; i < 3; i++) Box(window, EditionText.Get("UnitsSold"), i).Text = "5";
        Box(window, rateLabel, 2).BringIntoView();
        await layout();
        Capture("assigned-rates");
        await Press(window, EditionText.Get("SavePerformance"));
        await layout();
        await vm.Store.FinalizePeriod(pid);
        await navigate(Key.D6);
        await layout();
        var report = await vm.Store.Report(pid);
        Assert(report.Supervisor == expectedTotal, $"Unexpected total {report.Supervisor}");
        Assert(Visuals(window).OfType<DataGrid>().Single().Items.Count == 5, "Missing component rows.");
        Assert(Visuals(window).OfType<Wpf.Ui.Controls.Button>().Any(x => x.IsVisible && x.IsEnabled &&
            Equals(x.Content, EditionText.Get("ExportToExcel"))), "Supervisor export disabled.");
        Capture("supervisor-breakdown");
        vm.Workbook.Save(report, Path.Combine(output, "supervisor.xlsx"));
        vm.Workbook.Save(report.Sellers.Single(), Path.Combine(output, "seller.xlsx"));
        foreach (var key in new[]{Key.D1,Key.D5,Key.D7,Key.D8})
        {
            await navigate(key);
            await layout();
            Capture(key.ToString());
        }
        File.WriteAllText(Path.Combine(output, "seller-ui.ok"), "Created and edited a seller, populated all three method profiles, verified both answers to the switch confirmation, preserved seller fields, and saved one independent override.");

        TextBox[] Products() => Visuals(window).OfType<TextBox>().Where(x => x.IsVisible &&
            AutomationProperties.GetName(x) == productLabel && AutomationProperties.GetAutomationId(x).StartsWith("product-standard-", StringComparison.Ordinal)).ToArray();
        int RecruitmentInputs() => Visuals(window).OfType<TextBox>().Count(x => x.IsVisible &&
            AutomationProperties.GetName(x) == rewardLabel && !AutomationProperties.GetAutomationId(x).StartsWith("product-standard-", StringComparison.Ordinal));
        void CheckB(long[] values)
        {
            Assert(Products().Length == 3 && RecruitmentInputs() == 0, "Method B did not show exactly three products.");
            Assert(new[] {"Cedar Product", "Maple Product", "Pine Product"}.All(name => Labels(window).Contains(name)), "Product display names changed.");
            Assert(Labels(window).Count(x => x.StartsWith(EditionText.Get("ProductTiersCaption"), StringComparison.Ordinal)) == 3,
                "Independent product tier rates were not displayed.");
            for (int i = 0; i < values.Length; i++)
                Assert(Amount(Products()[i].Text) == values[i], "A product standard did not match its component identifier.");
        }
        void Capture(string name)
        {
            window.UpdateLayout();
            Save((FrameworkElement)window.Content, Path.Combine(output, name + ".png"));
        }
        static MethodComponent Sale(string name, long target)
        {
            var rule = MethodComponent.CreateForConfiguration(ComponentType.PeriodCommission, name);
            return rule with { Commission = [new(FinancialLimits.Standard, 100, 100, 0)], DefaultStandard = new(rule.Id, target, 2) };
        }
        static MethodComponent Recruitment(ComponentType type, long amount)
        {
            var rule = MethodComponent.Create(type);
            return rule with { Recruitment = [new(FinancialLimits.Standard, 1, 100)], DefaultStandard = new(rule.Id, Reward: amount) };
        }
        static MethodComponent Product(string name, long amount)
        {
            var rule = MethodComponent.CreateForConfiguration(ComponentType.ProductSales, name);
            return rule with { Recruitment = [new("Five", 5, 50m), new("Ten", 10, 125m)], DefaultStandard = new(rule.Id, Reward: amount) };
        }
        Task<long> SeedMethod(string name, MethodComponent[] components) =>
#if INTERNATIONAL_EDITION
            vm.Store.SaveMethod(0, name, MethodRules.Configured(components), currency: currency);
#else
            vm.Store.SaveMethod(0, name, MethodRules.Configured(components));
#endif
        string Input(long minor) =>
#if INTERNATIONAL_EDITION
            currency.Number(minor);
#else
            minor.ToString(System.Globalization.CultureInfo.InvariantCulture);
#endif
        long Amount(string text)
        {
#if INTERNATIONAL_EDITION
            Assert(currency.TryMinor(text, out long actual), "Invalid formatted monetary input.");
            return actual;
#else
            Assert(NumericInput.TryParse(text, out decimal actual), "Invalid formatted monetary input.");
            return (long)actual;
#endif
        }
    }
}
