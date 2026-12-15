using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CommissionManager.App;
using CommunityToolkit.Mvvm.Input;

// Optional test-runner hook loaded by the actual self-contained executable in a scratch profile.
public static class StartupHook
{
    public static void Initialize()
    {
        if (!Environment.GetCommandLineArgs().Contains("--isolated-verification") ||
            Environment.GetEnvironmentVariable("COMMISSIONMANAGER_TEST_PROFILE") is not { } profile ||
            Environment.GetEnvironmentVariable("COMMISSIONMANAGER_WPF_EVIDENCE") is not { } output)
            throw new InvalidOperationException("An isolated audit profile is required.");
        _ = Task.Run(async () =>
        {
            for (int i = 0; i < 300; i++)
            {
                if (Application.Current is { } app)
                {
                    await app.Dispatcher.InvokeAsync(async () =>
                    {
#if INTERNATIONAL_EDITION
                        string? mode = Environment.GetEnvironmentVariable("COMMISSIONMANAGER_WPF_MODE");
                        if (mode is "english-desktop" or "english-reopen")
                        {
                            try
                            {
                                await Program.VerifyEnglishDesktop(app, profile, output, mode == "english-reopen");
                                app.Shutdown();
                            }
                            catch (Exception e)
                            {
                                File.WriteAllText(Path.Combine(output, "desktop-error.txt"), e.ToString());
                                if (app.MainWindow?.DataContext is WorkspaceViewModel model) model.Dirty = false;
                                app.Shutdown(1);
                            }
                        }
                        else
#endif
                            await Test(app, profile, output);
                    }).Task.Unwrap();
                    return;
                }
                await Task.Delay(50);
            }
        });
    }

    private static async Task Test(Application app, string profile, string output)
    {
        try
        {
            for (int i = 0; app.MainWindow is not MainWindow { IsLoaded: true } && i < 300; i++)
                await Task.Delay(50);
            var window = app.MainWindow as MainWindow ?? throw new InvalidOperationException("The published window did not open.");
            var vm = (WorkspaceViewModel)window.DataContext;
            while (vm.Busy) await Task.Delay(50);
            string mode = Environment.GetEnvironmentVariable("COMMISSIONMANAGER_WPF_MODE") ?? "interactive";
            if (mode is "seller-defaults" or "seller-defaults-reopen")
            {
                await Program.VerifySellerDefaults(window, vm, output, mode == "seller-defaults-reopen", Navigate, Layout);
                app.Shutdown();
                return;
            }
            if (mode is "components" or "components-reopen")
            {
                await Program.VerifyComponents(window, vm, output, mode == "components-reopen", Navigate, Layout);
                app.Shutdown();
                return;
            }
            if (mode is "period-settings" or "period-reopen" or "period-interactive")
            {
                await Program.VerifyPeriodSettings(window, vm, output, mode, () => Navigate(Key.D4), InvokeButton, Layout);
                if (mode != "period-interactive") app.Shutdown();
                return;
            }
            await OpenMethods();
            await Layout();
            if (mode == "interactive") return;
            if (mode == "fault")
            {
                _ = app.Dispatcher.BeginInvoke(DispatcherPriority.Normal, (Action)(() => throw new InvalidOperationException("Synthetic dispatcher fault 1")));
                _ = app.Dispatcher.BeginInvoke(DispatcherPriority.Normal, (Action)(() => throw new InvalidOperationException("Synthetic dispatcher fault 2")));
                return;
            }
            if (mode == "reopen")
            {
                var methods = await vm.Store.Methods();
                var first = methods.Single(x => x.Name == "آزمون نگهداری سطح");
                var rules = (await vm.Store.Method(first.Id)).Rules;
                if (methods.Count != 2 || rules.Commission.Count != 2 || rules.Retail.Count != 2 || rules.Wholesale.Count != 2 ||
                    rules.Commission.Single(x => x.Name == "سطح دوم").CommissionMultiplier != 25.125m ||
                    rules.Wholesale.Single(x => x.Name == "سطح دوم").Multiplier != 25.125m)
                    throw new InvalidOperationException("Saved methods were not available after restart.");
                File.WriteAllText(Path.Combine(output, "published-restart.txt"), "Reopened two methods after restarting the exact self-contained app.");
            }
            else
            {
                var screenshots = Path.Combine(output, "screenshots");
                Directory.CreateDirectory(screenshots);
                await Program.VerifyLevelManagement(window, vm, screenshots, InvokeButton, Layout, async () =>
                {
                    await Navigate(Key.D1);
                    await OpenMethods();
                });
            }
            app.Shutdown();

            async Task OpenMethods()
            {
                using var config = JsonDocument.Parse(File.ReadAllText(Path.Combine(profile, "security.json")));
                string password = config.RootElement.GetProperty("baseSettingsPassword").GetString()!;
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
                timer.Tick += (_, _) =>
                {
                    var dialog = app.Windows.OfType<Window>().SingleOrDefault(w => w.Owner == window);
                    if (dialog is null) return;
                    timer.Stop();
                    Descendants(dialog).OfType<PasswordBox>().Single().Password = password;
                    dialog.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(dialog)!,
                        Environment.TickCount, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                };
                timer.Start();
                try { await Navigate(Key.D2); }
                finally { timer.Stop(); }
                if (vm.Title != "تنظیمات پایه") throw new InvalidOperationException("Base Settings did not open.");
            }

            Task Navigate(Key key) => ((IAsyncRelayCommand)window.InputBindings.OfType<KeyBinding>()
                .Single(binding => binding.Key == key && binding.Modifiers == ModifierKeys.Alt).Command).ExecuteAsync(null);
            Task Layout() => app.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ContextIdle).Task;
            Task InvokeButton(string label) => ((IAsyncRelayCommand)Descendants(window).OfType<Wpf.Ui.Controls.Button>()
                .Single(button => Equals(button.Content, label)).Command).ExecuteAsync(null);
        }
        catch (Exception e)
        {
            File.WriteAllText(Path.Combine(output, "published-test-error.txt"), e.ToString());
            if (app.MainWindow is MainWindow { DataContext: WorkspaceViewModel failed })
                failed.Dirty = false;
            app.Shutdown(1);
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject item)
    {
        yield return item;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(item); i++)
            foreach (var child in Descendants(VisualTreeHelper.GetChild(item, i))) yield return child;
    }
}
