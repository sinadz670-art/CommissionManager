using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommissionManager.App;
using CommissionManager.Application;
using CommissionManager.Infrastructure;
using CommissionManager.Reporting;
using Wpf.Ui.Appearance;

internal static partial class Program
{
    private static void RunDesktop(string[] args)
    {
        var clock = Stopwatch.StartNew();
        var location = new DatabaseLocation(args[1]);
        if (!Path.GetRelativePath(Path.GetTempPath(), location.Root).StartsWith("CM-", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Desktop verification requires an isolated CM scratch profile.");
        if (!File.Exists(location.FilePath)) throw new FileNotFoundException("Synthetic fixture missing.");
        var output = Path.GetFullPath(args[2]);
        var target = Path.Combine(output, "screenshots");
        Directory.CreateDirectory(target);
        var storage = new LocalStorage(location);
        storage.Initialize().GetAwaiter().GetResult();
        var app = new System.Windows.Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new Wpf.Ui.Markup.ThemesDictionary { Theme = ApplicationTheme.Light });
        app.Resources.MergedDictionaries.Add(new Wpf.Ui.Markup.ControlsDictionary());
        app.Resources["AppFont"] = new FontFamily("pack://application:,,,/CommissionManager.App;component/Assets/#Vazirmatn");
        var preferences = new PreferencesStore(location);
        preferences.Save(new(DisplayTheme.Light, false, location.Backups, 30));
        var vm = new WorkspaceViewModel(new CommissionStore(location, ApprovedRules.CreateEngine()), storage, new SellerWorkbook(), preferences
#if INTERNATIONAL_EDITION
            , new CurrencyPreferencesStore(location)
#endif
        );
        string securityFile = Path.Combine(location.Root, "security.json");
        if (!File.Exists(securityFile)) throw new FileNotFoundException("Fixture security configuration is required.");
        var window = new MainWindow(vm, new BaseSettingsAccess(securityFile)) { Title = "Commission Manager Audit", Width = 1240, Height = 690 };
        app.MainWindow = window;
        window.Closed += (_, _) => Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
        var stats = new List<object>();
        vm.Error += message => Console.Error.WriteLine(message);
        bool capturing = false;
        window.ContentRendered += async (_, _) =>
        {
            if (capturing) return;
            capturing = true;
            try
            {
                using var process = Process.GetCurrentProcess();
                while (vm.Busy) await Task.Delay(15);
                stats.Add(new { operation = "harness startup", ms = clock.Elapsed.TotalMilliseconds });
                if (args.Contains("interactive-grid"))
                {
                    await NavigateOwnerPage(1, verifyReload: false);
                    return;
                }
                if (args.Contains("level-hotfix"))
                {
                    await NavigateOwnerPage(1, verifyReload: false);
                    await VerifyLevelManagement(window, vm, target, InvokeButton, Layout,
                        async () =>
                        {
                            await NavigateOwnerPage(0, verifyReload: false);
                            await NavigateOwnerPage(1, verifyReload: false);
                        });
                    app.Shutdown();
                    return;
                }
                if (args.Contains("interactive-seller"))
                {
                    await NavigateOwnerPage(2, verifyReload: false);
                    await InvokeButton("فروشنده جدید");
                    await Layout();
                    if (vm.Dirty) throw new InvalidOperationException("Opening an untouched numeric form marked it dirty.");
                    File.WriteAllText(Path.Combine(output, "numeric-form-initialization.txt"),
                        "An isolated, untouched new-seller form remained clean after its numeric fields were normalized.");
                    return;
                }
                await NavigateOwnerPage(1, verifyReload: true);
                await NavigateOwnerPage(0, verifyReload: false);
                await NavigateOwnerPage(1, verifyReload: false, cancel: true);
                var store = vm.Store;
                var finalized = (await store.Periods()).First(p => p.Status == CommissionManager.Domain.PeriodStatus.Finalized);
                var seller = (await store.Report(finalized.Id)).Sellers[0];
                vm.Workbook.Save(seller, Path.Combine(output, "seller-1.1-synthetic.xlsx"));
                string[] pages = ["dashboard", "base-settings", "sellers", "periods", "seller-report", "supervisor", "history", "settings"];
                foreach (var mode in new[] { ApplicationTheme.Light, ApplicationTheme.Dark })
                {
                    preferences.Save(new(mode == ApplicationTheme.Dark ? DisplayTheme.Dark : DisplayTheme.Light, false, location.Backups, 30));
                    ApplicationThemeManager.Apply(mode);
                    foreach (var entry in pages.Select((name, index) => (name, index)))
                    {
                        var timer = Stopwatch.StartNew();
                        await NavigateOwnerPage(entry.index, verifyReload: false);
                        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ContextIdle);
                        process.Refresh();
                        stats.Add(new { operation = entry.name, theme = mode.ToString(), ms = timer.Elapsed.TotalMilliseconds,
                            workingBytes = process.WorkingSet64, peakBytes = process.PeakWorkingSet64 });
                        if (window.Content is not FrameworkElement visual) throw new InvalidOperationException();
                        string theme = mode.ToString().ToLowerInvariant();
                        Save(visual, Path.Combine(target, $"{entry.name}-{theme}.png"));
                        if (entry.index == 4)
                        {
                            var ceiling = Descendants(visual).OfType<TextBlock>().Single(x => x.Text == "سقف مبلغ (شامل)");
                            if (Descendants(visual).OfType<TextBlock>().Any(x => x.Text is "سقف مبلغ (غیرشامل)" or "ضریب مسئول فروش"))
                                throw new InvalidOperationException("Seller UI exposes an obsolete or confidential label.");
                            await ShowSection(ceiling);
                            Save(visual, Path.Combine(target, $"seller-thresholds-{theme}.png"));
                        }
                    }
                }
                await CaptureDraftEditor();
                foreach (var size in new[] { (1366, 768), (1920, 1080) })
                    foreach (double scale in new[] { 1d, 1.25d, 1.5d })
                    {
                        window.Width = size.Item1 / scale;
                        window.Height = size.Item2 / scale;
                        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ContextIdle);
                        stats.Add(new { operation = "simulated DIP viewport", pixels = $"{size.Item1}x{size.Item2}", scale,
                            requestedWidth = window.Width, requestedHeight = window.Height, width = window.ActualWidth, height = window.ActualHeight });
                    }
                window.Width = 1240;
                window.Height = 690;
                await Task.Delay(12000);
                process.Refresh();
                var cpu = process.TotalProcessorTime;
                var idle = Stopwatch.StartNew();
                await Task.Delay(5000);
                process.Refresh();
                stats.Add(new { operation = "settled idle", ms = idle.Elapsed.TotalMilliseconds,
                    cpuMs = (process.TotalProcessorTime - cpu).TotalMilliseconds, workingBytes = process.WorkingSet64,
                    peakBytes = process.PeakWorkingSet64, dpi = VisualTreeHelper.GetDpi(window).PixelsPerInchX,
                    width = window.ActualWidth, height = window.ActualHeight });
                File.WriteAllText(Path.Combine(output, "desktop-performance.json"), JsonSerializer.Serialize(stats, new JsonSerializerOptions { WriteIndented = true }));
                if (args.Length > 3 && args[3] == "hold") return;
                window.Close();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                Environment.ExitCode = 1;
                window.Close();
            }
        };
        async Task NavigateOwnerPage(int index, bool verifyReload, bool cancel = false)
        {
            if (vm.Dirty)
                throw new InvalidOperationException("An untouched form marked itself dirty during desktop navigation.");
            var access = window.InputBindings.OfType<KeyBinding>().Single(x => x.Modifiers == ModifierKeys.Alt && x.Key == (Key)((int)Key.D1 + index));
            if (access.Command is not CommunityToolkit.Mvvm.Input.IAsyncRelayCommand command)
                throw new InvalidOperationException("Missing production navigation command.");

            Exception? dialogError = null;
            bool promptObserved = false;
            string previousPage = vm.Title;
            string original = File.ReadAllText(securityFile);
            using var config = JsonDocument.Parse(original);
            string expected = config.RootElement.GetProperty("baseSettingsPassword").GetString()!;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            timer.Tick += (_, _) =>
            {
                var dialog = app.Windows.OfType<Window>().SingleOrDefault(x => x.Owner == window &&
                    x.Title == "دسترسی به تنظیمات پایه");
                if (dialog is null) return;
                timer.Stop();
                promptObserved = true;
                try
                {
                    var password = Descendants(dialog).OfType<PasswordBox>().Single();
                    if (cancel) Press(dialog, Key.Escape);
                    else if (verifyReload)
                    {
                        password.Password = "synthetic-wrong";
                        Save((FrameworkElement)dialog.Content, Path.Combine(target, "password-masked.png"));
                        Press(dialog, Key.Enter);
                        if (!dialog.IsVisible || !Descendants(dialog).OfType<TextBlock>().Any(x => x.Text == "رمز عبور نادرست است."))
                            throw new InvalidOperationException("Wrong password did not stay blocked.");
                        Save((FrameworkElement)dialog.Content, Path.Combine(target, "password-rejected.png"));
                        File.WriteAllText(securityFile, """{"baseSettingsPassword":"synthetic-rotation"}""");
                        password.Password = expected;
                        Press(dialog, Key.Enter);
                        if (!dialog.IsVisible) throw new InvalidOperationException("Stale credentials were accepted.");
                        password.Password = "synthetic-rotation";
                        Press(dialog, Key.Enter);
                    }
                    else
                    {
                        password.Password = expected;
                        Press(dialog, Key.Enter);
                    }
                    if (dialog.IsVisible) throw new InvalidOperationException("Accepted password did not close the prompt.");
                }
                catch (Exception error)
                {
                    dialogError = error;
                    if (dialog.IsVisible) dialog.Close();
                }
                finally { if (verifyReload) File.WriteAllText(securityFile, original); }
            };
            if (index == 1) timer.Start();
            try { await command.ExecuteAsync(null); }
            finally { timer.Stop(); }
            if (dialogError is not null) throw dialogError;
            if (index == 1 && (!promptObserved || vm.Title != (cancel ? previousPage : "تنظیمات پایه")))
                throw new InvalidOperationException("The protected route did not enforce its dialog outcome.");
            if (cancel) File.AppendAllText(Path.Combine(output, "password-verification.txt"),
                "Leaving Base Settings locked it again; the next modal appeared and WPF Escape kept the previous page." + Environment.NewLine);
            if (verifyReload)
            {
                const string note = "The production Alt+2 navigation command reached the shared modal. WPF Enter handler rejected wrong and rotated-old credentials, accepted the changed fixture JSON without restart.";
                File.AppendAllText(Path.Combine(output, "password-verification.txt"), note + Environment.NewLine);
            }
        }

        async Task CaptureDraftEditor()
        {
            await NavigateOwnerPage(3, verifyReload: false);
            await Layout();
            var draft = (await vm.Store.Periods()).First(x => x.Status == CommissionManager.Domain.PeriodStatus.Draft);
            Field<ComboBox>("سال").SelectedValue = draft.Year;
            Field<ComboBox>("ماه").SelectedValue = draft.Month;
            Field<ComboBox>("دوره فروش").SelectedValue = draft.Id;
            await InvokeButton("نمایش دوره");
            await Layout();
            var table = Descendants(window).OfType<DataGrid>().Single();
            table.SelectedIndex = 0;
            await InvokeButton("ویرایش عملکرد");
            await Layout();
            var label = Descendants(window).OfType<TextBlock>().Single(x => x.Text == "نسخه روش دوره");
            if (VisualTreeHelper.GetParent(label) is not StackPanel stack ||
                stack.Children[1] is not TextBox { IsReadOnly: true, IsTabStop: false } assigned || !assigned.Text.Contains("نسخه") ||
                Descendants(stack).OfType<ComboBox>().Any() || vm.Dirty)
                throw new InvalidOperationException("The method version is editable or initial binding changed the form state.");
            await ShowSection(label);
            Save((FrameworkElement)window.Content, Path.Combine(target, "period-method-read-only.png"));
            File.WriteAllText(Path.Combine(output, "period-version-ui.txt"),
                "Drove the production period picker and performance editor against a synthetic draft. The assigned method/version is read-only and copyable, and binding the saved values kept the form clean.");
        }

        T Field<T>(string label) where T : FrameworkElement
        {
            var text = Descendants(window).OfType<TextBlock>().Single(x => x.Text == label);
            var field = (StackPanel)VisualTreeHelper.GetParent(text);
            return field.Children.OfType<T>().Single();
        }

        Task Layout() => window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ContextIdle).Task;

        async Task ShowSection(TextBlock label)
        {
            var page = Descendants(window).OfType<ScrollViewer>().Single(x => x.GetType().Name == "PageScrollViewer");
            var origin = label.TransformToAncestor(page).Transform(new Point());
            page.ScrollToVerticalOffset(page.VerticalOffset + origin.Y - 170);
            await Layout();
        }

        async Task InvokeButton(string label)
        {
            var button = Descendants(window).OfType<Wpf.Ui.Controls.Button>().Single(x => Equals(x.Content, label));
            if (button.Command is not CommunityToolkit.Mvvm.Input.IAsyncRelayCommand command)
                throw new InvalidOperationException($"Missing command for {label}");
            await command.ExecuteAsync(null);
        }

        static void Press(Window dialog, Key key)
        {
            var source = PresentationSource.FromVisual(dialog)!;
            dialog.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key)
            {
                RoutedEvent = Keyboard.PreviewKeyDownEvent
            });
        }

        static IEnumerable<DependencyObject> Descendants(DependencyObject visual)
        {
            yield return visual;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(visual); i++)
                foreach (var child in Descendants(VisualTreeHelper.GetChild(visual, i)))
                    yield return child;
        }
        window.Show();
        Dispatcher.Run();
    }

    private static void Save(FrameworkElement visual, string path)
    {
        var dpi = VisualTreeHelper.GetDpi(visual);
        var image = new RenderTargetBitmap((int)Math.Ceiling(visual.ActualWidth * dpi.DpiScaleX),
            (int)Math.Ceiling(visual.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        image.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }
}

