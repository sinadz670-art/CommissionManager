using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using CommissionManager.Application;
using CommissionManager.Infrastructure;
using CommissionManager.Reporting;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace CommissionManager.App;

public partial class App : System.Windows.Application
{
    private Mutex? mutex;
    private ServiceProvider? services;
    private bool stoppingAfterFault;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            string appRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CommissionManager-English");
            string instanceName = "Local\\CommissionManager.English.Desktop";
            string? isolatedProfile = null;
            if (e.Args.Contains("--isolated-verification", StringComparer.Ordinal))
            {
                string profile = Environment.GetEnvironmentVariable("COMMISSIONMANAGER_TEST_PROFILE") ?? "";
                string name = Path.GetFileName(profile);
                if (!name.StartsWith("CMEN-", StringComparison.Ordinal) ||
                    !Guid.TryParseExact(name.AsSpan(5), "N", out var profileId) ||
                    !string.Equals(Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(profile) ?? ""),
                        Path.TrimEndingDirectorySeparator(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) ||
                    !Directory.Exists(profile) || File.GetAttributes(profile).HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidOperationException("The verification profile path is invalid.");
                isolatedProfile = appRoot = profile;
                instanceName += ".Test." + profileId.ToString("N");
            }
            mutex = new Mutex(true, instanceName, out bool first);
            if (!first)
            {
                MessageBox.Show("Commission Manager International is already running.", "Commission Manager — International Edition");
                Shutdown();
                return;
            }

            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("en-US");
            var location = new DatabaseLocation(appRoot);
            string securityPath = Path.Combine(location.Settings, "security.json");
            Directory.CreateDirectory(location.Settings);
            var currencies = new CurrencyPreferencesStore(location);
            currencies.Load();
            if (currencies.Default is null && !CurrencySettingsPanel.ConfigureFirstLaunch(currencies, securityPath))
            {
                Shutdown();
                return;
            }
            Directory.CreateDirectory(location.Logs);
            Log.Logger = new LoggerConfiguration().WriteTo.File(Path.Combine(location.Logs, "commission-.log"),
                rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30).CreateLogger();
            DispatcherUnhandledException += StopAfterUnexpectedDesktopError;
            services = new ServiceCollection()
                .AddSingleton(location).AddSingleton(currencies).AddSingleton(new BaseSettingsAccess(securityPath)).AddSingleton(ApprovedRules.CreateEngine())
                .AddSingleton<ICommissionStore, CommissionStore>().AddSingleton<ILocalStorage, LocalStorage>()
                .AddSingleton<SellerWorkbook>().AddSingleton<PreferencesStore>()
                .AddSingleton<WorkspaceViewModel>().AddSingleton<MainWindow>().BuildServiceProvider();
            await services.GetRequiredService<ILocalStorage>().Initialize();
            var window = services.GetRequiredService<MainWindow>();
            MainWindow = window;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Initialization failed");
            MessageBox.Show($"The application could not start.\n{ex.Message}", "Commission Manager — International Edition",
                MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK, MessageBoxOptions.None);
            Shutdown(1);
        }
    }

    private void StopAfterUnexpectedDesktopError(object sender, DispatcherUnhandledExceptionEventArgs args)
    {
        args.Handled = true;
        if (stoppingAfterFault) return;
        stoppingAfterFault = true;
        Log.Error(args.Exception, "Unhandled desktop error. Closing the invalid workspace.");
        if (MainWindow is MainWindow window) window.StopAfterFault();
        // Close on the dispatcher after the failed callback unwinds. A modal here pumps
        // layout again and can recursively encounter the same fault.
        Dispatcher.BeginInvoke(DispatcherPriority.Send, () => Shutdown(1));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        services?.Dispose();
        mutex?.Dispose();
        Log.CloseAndFlush();
        base.OnExit(e);
        if (stoppingAfterFault)
            MessageBox.Show("The application closed after an unexpected error. Details are in the local log.",
                "Commission Manager — International Edition", MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK,
                MessageBoxOptions.None);
    }
}
