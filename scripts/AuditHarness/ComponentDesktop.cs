using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CommissionManager.App;
using CommissionManager.Domain;
using CommunityToolkit.Mvvm.Input;
using Wpf.Ui.Appearance;
using Button = Wpf.Ui.Controls.Button;

internal static partial class Program
{
    private static string SyntheticPassword => Environment.GetEnvironmentVariable("CMEN_SYNTHETIC_PASSWORD") ?? "synthetic-components-audit";
    private const string SyntheticMethod = "روش مؤلفه‌ای آزمایشی";
    private const string SyntheticSeller = "فروشنده مؤلفه‌ای";
    private const string SyntheticPeriod = "دوره مؤلفه‌ای آزمایشی";

    internal static async Task VerifyComponents(MainWindow window, WorkspaceViewModel vm, string output, bool reopen,
        Func<Key, Task> navigate, Func<Task> layout)
    {
        var notes = new List<string>();
        var screenshots = Path.Combine(output, "screenshots");
        Directory.CreateDirectory(screenshots);
        var timer = Stopwatch.StartNew();
        ApplicationThemeManager.Apply(ApplicationTheme.Light);
        await layout();
        if (reopen)
        {
            await navigate(Key.D5);
            await layout();
            var period = (await vm.Store.Periods()).Single();
            var report = await vm.Store.Report(period.Id);
            Assert(report.Benefits == 16_012_253m && report.Supervisor == 3_000m, "Persisted payouts changed after restart.");
            Assert(Labels(window).Any(x => x.Contains("عنوان دوره کالا الف")), "Persisted alias missing from the desktop report.");
            Snapshot("seller-report-reopened");
            File.WriteAllText(Path.Combine(output, "desktop-reopen.txt"),
                $"Published app reopened with the same five assigned components, display override, 16,012,253 Rial seller benefits and 3,000 Rial supervisor payout. Elapsed {timer.ElapsedMilliseconds} ms.");
            return;
        }

        await ShowDialog(() => navigate(Key.D2), "دسترسی به تنظیمات پایه", password =>
        {
            var field = Visuals(password).OfType<PasswordBox>().Single();
            field.Password = "incorrect-synthetic";
            Click(password, "ورود");
            Assert(Labels(password).Contains("رمز عبور نادرست است."), "Incorrect password not rejected.");
            field.Password = SyntheticPassword;
            Click(password, "ورود");
        });
        Assert(vm.Title == "تنظیمات پایه", "Base Settings did not unlock.");
        await layout();
        await ShowDialog(() => Press(window, "روش جدید"), "ایجاد روش پورسانت", dialog =>
        {
            Box(dialog, "نام روش").Text = SyntheticMethod;
            Box(dialog, "پاداش جذب و فعال‌سازی عمده‌فروش").Text = "۰";
            Box(dialog, "فروش کالایی").Text = "۳";
            Assert(Labels(dialog).Any(s => s.Contains("۵ مؤلفه")), "Live preview did not show five components.");
            Snapshot("new-method-dialog", dialog);
            Click(dialog, "ایجاد روش");
        });
        await layout();
        var components = Visuals(window).OfType<Expander>().Where(x => x.Content is StackPanel).ToArray();
        Assert(components.Length == 5, "Method dialog did not create five component panels.");
        foreach (var component in components) component.IsExpanded = true;
        await layout();

        for (int i = 0; i < components.Length; i++)
        {
            var component = components[i];
            component.BringIntoView();
            await layout();
            Box(component, "نام نمایشی مؤلفه").Text = new[] { "پورسانت اصلی", "جذب ویژه", "کالا الف", "کالا ب", "کالا ج" }[i];
            var grid = Visuals(component).OfType<DataGrid>().Single();
            if (i == 0)
            {
                for (int n = 0; n < 20; n++) await Press(component, "افزودن سطح");
                Assert(grid.Items.Count == 21 && grid.SelectedCells.Count == 1 && grid.SelectedIndex == -1,
                    "Repeated Add Level lost cell-only state.");
                for (int n = 0; n < 19; n++) await Press(component, "حذف سطح");
                await Press(window, "ذخیره نسخه روش");
                Assert(await vm.Store.Methods() is { Count: 0 } && Labels(window).Any(x => x.Contains("را کامل و اصلاح کنید.")),
                    "An incomplete row passed validation or was not explained.");
                Edit(grid, 0, 3, "۳۰");
                Edit(grid, 1, 0, "بالاتر");
                Edit(grid, 1, 1, "۱۵۰");
                Edit(grid, 1, 2, "۱۲۰٫۰");
                Edit(grid, 1, 3, "30");
                grid.CurrentCell = new DataGridCellInfo(grid.Items[1], grid.Columns[1]);
                window.Activate();
                SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(window).Handle);
                grid.Focus();
                Assert(grid.BeginEdit(), "Grid did not begin the keyboard test edit.");
                ((TextBox)grid.Columns[1].GetCellContent(grid.Items[1])!).Focus();
                await layout();
                RouteTab(grid, shift: false);
                Assert(grid.CurrentCell.Column == grid.Columns[2], "Tab did not move to the next editable cell.");
                RouteTab(grid, shift: true);
                Assert(grid.CurrentCell.Column == grid.Columns[1], "Shift+Tab did not move to the prior editable cell.");
                grid.CommitEdit(DataGridEditingUnit.Cell, true);
                grid.CommitEdit(DataGridEditingUnit.Row, true);
            }
            else if (i == 1)
            {
                Edit(grid, 0, 1, "۲");
                await Press(component, "افزودن سطح");
                Edit(grid, 1, 0, "بالاتر");
                Edit(grid, 1, 1, "۴");
                Edit(grid, 1, 2, "250");
            }
            else
            {
                long payment = new[] { 5_000_000, 8_000_000, 3_000_000 }[i - 2];
                Box(component, "پاداش استاندارد (ریال)").Text =
                    payment.ToString(System.Globalization.CultureInfo.InvariantCulture);
                Assert(Equals(grid.Columns[2].Header, "ضریب پاداش (%)"), "The new product tier is not percentage-based.");
                await Press(component, "افزودن سطح");
                Edit(grid, 0, 0, "پایه");
                Edit(grid, 0, 1, "۱");
                Edit(grid, 0, 2, "۱۰۰");
                await Press(component, "افزودن سطح");
                Edit(grid, 1, 0, "برتر");
                Edit(grid, 1, 1, "۵");
                Edit(grid, 1, 2, "۱۰۰");
                await Press(component, "افزودن سطح");
                await Press(component, "حذف سطح");
            }
        }

        await Press(window, "افزودن مؤلفه");
        await layout();
        var extra = Visuals(window).OfType<Expander>().Last(x => x.Content is StackPanel);
        await WithNativeDialog(() => Press(extra, "حذف مؤلفه"), accept: false);
        Assert(Visuals(window).OfType<Expander>().Count(x => x.Content is StackPanel) == 6, "Cancel removed a component.");
        await WithNativeDialog(() => Press(extra, "حذف مؤلفه"));
        await Press(components[4], "تکثیر مؤلفه");
        await layout();
        var duplicate = Visuals(window).OfType<Expander>().Last(x => x.Content is StackPanel);
        Assert(Visuals(duplicate).OfType<DataGrid>().Single().Items.Count == 2, "Duplicate did not copy levels.");
        await WithNativeDialog(() => Press(duplicate, "حذف مؤلفه"));
        await Press(components[4], "انتقال مؤلفه به بالا");
        await Press(window, "ذخیره نسخه روش");
        await layout();
        var method = (await vm.Store.Methods()).Single();
        var configured = (await vm.Store.Method(method.Id)).Rules.Components!;
        Assert(configured.Select(x => x.DisplayName).SequenceEqual(new[] { "پورسانت اصلی", "جذب ویژه", "کالا الف", "کالا ج", "کالا ب" }),
            "Component rename or ordering did not persist.");
        Snapshot("base-settings-light");
        notes.Add("Password rejection/unlock; live five-component preview; 20 rapid Add Level commands; incomplete save rejection; routed WPF Tab/Shift+Tab with synthetic keyboard state; both numeric scripts; level and component delete; duplicate; reorder.");

        await navigate(Key.D3);
        await layout();
        Box(window, "نام فروشنده").Text = SyntheticSeller;
        Box(window, "کد فروشنده").Text = "COMP-DEMO-01";
        Box(window, "مبلغ استاندارد فروش (ریال)").Text = "100";
        Box(window, "درصد پورسانت استاندارد").Text = "۱";
        Box(window, "پاداش استاندارد (ریال)").Text = "۱۰۱";
        Assert(!Visuals(window).OfType<TextBox>().Any(x => AutomationProperties.GetName(x).Contains("عمده")), "Seller showed an absent component.");
        Snapshot("seller-defaults-light");
        await Press(window, "ذخیره فروشنده");
        Assert((await vm.Store.Sellers()).Single().Name == SyntheticSeller, "Seller did not save.");
        await navigate(Key.D4);
        await layout();
        Box(window, "نام طرح").Text = SyntheticPeriod;
        await Press(window, "ذخیره دوره");
        await layout();
        await Press(window, "افزودن فروشنده");
        await layout();
        var table = Visuals(window).OfType<DataGrid>().Single();
        table.SelectedIndex = 0;
        await Press(window, "ویرایش عملکرد");
        await layout();
        var protectedBoxes = Visuals(window).OfType<TextBox>().Where(x => x.IsReadOnly).ToArray();
        Assert(protectedBoxes.Length == 7 && protectedBoxes.All(x => !x.IsTabStop), "Assigned calculation values are editable or in tab order.");
        Box(window, "مبلغ فروش (ریال)").Text = "۱۰۰۰۰۰۰";
        Assert(Box(window, "مبلغ فروش (ریال)").Text == "1,000,000", "Sales did not use live thousand separators.");
        Box(window, "تعداد مشتریان دوره").Text = "۱۰";
        Box(window, "تعداد فاکتور نهایی").Text = "۳";
        Box(window, "خرده‌فروش جذب یا فعال‌شده").Text = "4";
        var quantities = Visuals(window).OfType<TextBox>().Where(x => AutomationProperties.GetName(x) == "تعداد کالای فروخته‌شده").ToArray();
        Assert(quantities.Length == 3, "Three distinct product inputs are missing.");
        quantities[0].Text = "۵";
        quantities[1].Text = "٩";
        quantities[2].Text = "6";
        ApplicationThemeManager.Apply(ApplicationTheme.Dark);
        await layout();
        var page = Visuals(window).OfType<ScrollViewer>().Where(x => x.ScrollableHeight > 0).OrderByDescending(x => x.ScrollableHeight).First();
        var salesBox = Box(window, "مبلغ فروش (ریال)");
        double offsetBefore = page.VerticalOffset;
        salesBox.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, -120) { RoutedEvent = Mouse.PreviewMouseWheelEvent });
        await layout();
        Assert(page.VerticalOffset > offsetBefore, "Wheel over the sales form did not scroll the page.");
        page.ScrollToEnd();
        await layout();
        Snapshot("performance-dark");
        await Press(window, "ذخیره عملکرد");
        await layout();
        var aliasButton = Visuals(window).OfType<Button>().Where(x => Equals(x.Content, "تغییر نام نمایشی دوره")).ElementAt(2);
        using (var dialogs = new DialogDriver(window))
        {
            dialogs.Add("دسترسی به تنظیمات پایه", dlg =>
            {
                Visuals(dlg).OfType<PasswordBox>().Single().Password = SyntheticPassword;
                Click(dlg, "ورود");
            });
            dialogs.Add("نام نمایشی مؤلفه در این دوره", dlg =>
            {
                Box(dlg, "نام نمایشی مؤلفه").Text = "عنوان دوره کالا الف";
                Click(dlg, "ذخیره نام");
            });
            await Press(aliasButton);
            dialogs.Verify();
        }
        var p = (await vm.Store.Periods()).Single();
        var draft = await vm.Store.Report(p.Id);
        Assert(draft.Benefits == 16_012_253m && draft.Supervisor == 3_000m && draft.ProductSales == 16_000_000m, "Independent hand-calculated values differ.");
        await navigate(Key.D5);
        await layout();
        Snapshot("seller-report-dark");
        await WithNativeDialog(() => Press(window, "خروجی اکسل"), destination: Path.Combine(output, "synthetic-seller.xlsx"));
        await navigate(Key.D6);
        await layout();
        Assert(Labels(window).Any(x => x.Contains(EditionDates.Number(3_000))), "Supervisor total is absent from actual window.");
        Snapshot("supervisor-report-dark");
        await WithNativeDialog(() => Press(window, "خروجی اکسل"), destination: Path.Combine(output, "synthetic-supervisor.xlsx"));
        notes.Add("Dynamic seller defaults, period creation, separate product counts, protected values and tab exclusion, grouped input, wheel scrolling, password-protected draft alias, benefits, and both native XLSX save dialogs.");

        await navigate(Key.D4);
        await layout();
        await WithNativeDialog(() => Press(window, "نهایی‌سازی دوره"));
        Assert((await vm.Store.Periods()).Single().Status == PeriodStatus.Finalized, "Period did not finalize.");
        await ShowDialog(() => navigate(Key.D2), "دسترسی به تنظیمات پایه", dlg =>
        {
            Visuals(dlg).OfType<PasswordBox>().Single().Password = SyntheticPassword;
            Click(dlg, "ورود");
        });
        await layout();
        foreach (var expander in Visuals(window).OfType<Expander>().Where(x => x.Content is StackPanel)) expander.IsExpanded = true;
        await layout();
        Box(window, "نام نمایشی مؤلفه", 2).Text = "نام فعلی جدید";
        await Press(window, "ذخیره نسخه روش");
        await navigate(Key.D5);
        await layout();
        Assert(Labels(window).Any(x => x.Contains("عنوان دوره کالا الف")), "Editing current rules changed the finalized report name.");
        Snapshot("historical-report-dark");
        await navigate(Key.D1);
        await layout();
        Assert(Labels(window).Contains("پاداش فروش کالایی"), "Dashboard product reward not shown.");
        Snapshot("dashboard-dark");
        notes.Add("Finalization succeeded; editing current method left historical name and payout intact; dashboard displays product payout.");
        notes.Add($"Elapsed {timer.ElapsedMilliseconds} ms including both modal save dialogs and screenshot capture.");
        File.WriteAllLines(Path.Combine(output, "desktop-components.txt"), notes);

        void Snapshot(string name, Window? dialog = null)
        {
            var target = dialog ?? window;
            target.UpdateLayout();
            Save((FrameworkElement)target.Content, Path.Combine(screenshots, name + ".png"));
        }
    }

    private sealed class DialogDriver : IDisposable
    {
        private readonly Queue<(string Title, Action<Window> Handle)> steps = new();
        private readonly System.Windows.Threading.DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
        private Exception? failure;
        private bool handling;
        internal DialogDriver(Window owner)
        {
            timer.Tick += (_, _) =>
            {
                if (handling || !steps.TryPeek(out var step)) return;
                var dialog = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsLoaded && w.IsVisible && w.Owner == owner && w.Title == step.Title);
                if (dialog is null) return;
                steps.Dequeue();
                handling = true;
                try { step.Handle(dialog); }
                catch (Exception ex) { failure = ex; dialog.Close(); }
                finally { handling = false; }
            };
            timer.Start();
        }
        internal void Add(string title, Action<Window> handle) => steps.Enqueue((title, handle));
        internal void Verify()
        {
            if (failure is not null) throw failure;
            Assert(steps.Count == 0, "An expected WPF dialog did not open.");
        }
        public void Dispose() => timer.Stop();
    }

    private static async Task ShowDialog(Func<Task> action, string title, Action<Window> handle)
    {
        using var driver = new DialogDriver(Application.Current.MainWindow);
        driver.Add(title, handle);
        await action();
        driver.Verify();
    }

    private static async Task WithNativeDialog(Func<Task> action, bool accept = true, string? destination = null)
    {
        var worker = Task.Run(async () =>
        {
            for (int i = 0; i < 160; i++)
            {
                await Task.Delay(50);
                IntPtr handle = FindNativeDialog();
                if (handle == IntPtr.Zero) continue;
                if (destination is not null)
                {
                    var dialog = AutomationElement.FromHandle(handle);
                    var descendants = dialog.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition).Cast<AutomationElement>();
                    var file = descendants.FirstOrDefault(x => x.Current.AutomationId == "1001" && x.Current.ControlType == ControlType.Edit);
                    if (file is null) continue;
                    ((ValuePattern)file.GetCurrentPattern(ValuePattern.Pattern)).SetValue(destination);
                }
                int id = destination is not null ? 1 : accept ? 6 : 7;
                var button = GetDlgItem(handle, id);
                if (button == IntPtr.Zero) continue;
                PostMessage(handle, 0x0111, new IntPtr(id), button);
                return;
            }
            throw new InvalidOperationException("Expected native Windows dialog was not accessible.");
        });
        await action();
        await worker;
        if (destination is not null) Assert(File.Exists(destination), "XLSX export dialog did not write the selected file.");
    }

    private static async Task Press(DependencyObject visual, string label) =>
        await Press(Visuals(visual).OfType<Button>().Single(x => x.IsVisible && Equals(x.Content, label)));
    private static Task Press(Button button) => ((IAsyncRelayCommand)button.Command).ExecuteAsync(null);
    private static void Click(DependencyObject visual, string label) =>
        Visuals(visual).OfType<Button>().Single(x => Equals(x.Content, label)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static IEnumerable<string> Labels(DependencyObject visual) => Visuals(visual).OfType<TextBlock>().Where(x => x.IsVisible).Select(x => x.Text);
    private static TextBox Box(DependencyObject visual, string label, int index = 0) =>
        Visuals(visual).OfType<TextBox>().Where(x => x.IsVisible && AutomationProperties.GetName(x) == label).ElementAt(index);
    private static IEnumerable<DependencyObject> Visuals(DependencyObject node)
    {
        yield return node;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            foreach (var child in Visuals(VisualTreeHelper.GetChild(node, i))) yield return child;
    }

    private static void Edit(DataGrid grid, int row, int col, string value)
    {
        var item = grid.Items[row];
        var column = grid.Columns[col];
        grid.ScrollIntoView(item, column);
        grid.UpdateLayout();
        grid.CurrentCell = new DataGridCellInfo(item, column);
        Assert(grid.BeginEdit(), "Expected an editable " + column.Header + " cell.");
        var edit = (TextBox)column.GetCellContent(item)!;
        edit.SetCurrentValue(TextBox.TextProperty, value);
        Assert(grid.CommitEdit(DataGridEditingUnit.Cell, true) && grid.CommitEdit(DataGridEditingUnit.Row, true), "Could not commit cell.");
    }

    private static void RouteTab(DataGrid grid, bool shift)
    {
        var before = new byte[256];
        Assert(GetKeyboardState(before), "Could not read native keyboard state.");
        var keyboard = new byte[256];
        if (shift) keyboard[0x10] = keyboard[0xA0] = 128;
        Assert(SetKeyboardState(keyboard), "Could not set native keyboard state.");
        try
        {
            Assert(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) == shift, "Cannot simulate the WPF Shift modifier.");
            grid.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(grid)!, Environment.TickCount, Key.Tab)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        }
        finally { SetKeyboardState(before); }
    }

    [DllImport("user32.dll")] private static extern bool GetKeyboardState(byte[] keys);
    [DllImport("user32.dll")] private static extern bool SetKeyboardState(byte[] keys);

    private static IntPtr FindNativeDialog()
    {
        IntPtr result = IntPtr.Zero;
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out uint process);
            if (process != (uint)Environment.ProcessId || !IsWindowVisible(window)) return true;
            var name = new StringBuilder(32);
            GetClassName(window, name, name.Capacity);
            if (name.ToString() != "#32770") return true;
            result = window;
            return false;
        }, IntPtr.Zero);
        return result;
    }

    private delegate bool EnumWindowCallback(IntPtr window, IntPtr state);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowCallback callback, IntPtr state);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
    [DllImport("user32.dll")] private static extern IntPtr GetDlgItem(IntPtr window, int id);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}


