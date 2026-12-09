using CommissionManager.Domain;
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
            string appRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), EditionProfile.LocalDataDirectory);
            string instanceName = EditionProfile.Mutex;
            string? isolatedProfile = null;
            if (e.Args.Contains("--isolated-verification", StringComparer.Ordinal))
            {
                string profile = Environment.GetEnvironmentVariable("COMMISSIONMANAGER_TEST_PROFILE") ?? "";
                string name = Path.GetFileName(profile);
                if (!name.StartsWith(EditionProfile.TestProfilePrefix, StringComparison.Ordinal) ||
                    !Guid.TryParseExact(name.AsSpan(EditionProfile.TestProfilePrefix.Length), "N", out var profileId) ||
                    !string.Equals(Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(profile) ?? ""),
                        Path.TrimEndingDirectorySeparator(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) ||
                    !Directory.Exists(profile) || File.GetAttributes(profile).HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidOperationException(EditionText.Get("TheVerificationProfilePathIsInvalid"));
                isolatedProfile = appRoot = profile;
                instanceName += ".Test." + profileId.ToString("N");
            }
            mutex = new Mutex(true, instanceName, out bool first);
            if (!first)
            {
                MessageBox.Show(EditionText.Get("CommissionManagerInternationalIsAlreadyRunning"), EditionText.Get("CommissionManagerInternationalEdition"));
                Shutdown();
                return;
            }

            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo(EditionProfile.UiCultureName);
#if INTERNATIONAL_EDITION
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("en-US");
#endif
            var location = new DatabaseLocation(appRoot);
#if INTERNATIONAL_EDITION
            string securityPath = Path.Combine(location.Settings, "security.json");
            Directory.CreateDirectory(location.Settings);
            var currencies = new CurrencyPreferencesStore(location);
            currencies.Load();
            if (currencies.Default is null && !CurrencySettingsPanel.ConfigureFirstLaunch(currencies, securityPath))
            {
                Shutdown();
                return;
            }
#else
            int option = Array.IndexOf(e.Args, "--security-config");
            string securityPath = option < 0 ? Path.Combine(AppContext.BaseDirectory, "security.json")
                : option + 1 < e.Args.Length && Path.IsPathFullyQualified(e.Args[option + 1]) ? e.Args[option + 1] : "";
            if (isolatedProfile is not null) securityPath = Path.Combine(isolatedProfile, "security.json");
#endif
            Directory.CreateDirectory(location.Logs);
            Log.Logger = new LoggerConfiguration().WriteTo.File(Path.Combine(location.Logs, "commission-.log"),
                rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30).CreateLogger();
            DispatcherUnhandledException += StopAfterUnexpectedDesktopError;
            services = new ServiceCollection()
#if INTERNATIONAL_EDITION
                .AddSingleton(location).AddSingleton(currencies).AddSingleton(new BaseSettingsAccess(securityPath)).AddSingleton(ApprovedRules.CreateEngine())
#else
                .AddSingleton(location).AddSingleton(new BaseSettingsAccess(securityPath)).AddSingleton(ApprovedRules.CreateEngine())
#endif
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
            MessageBox.Show($"{EditionText.Get("TheApplicationCouldNotStart")}{ex.Message}", EditionText.Get("CommissionManagerInternationalEdition"),
#if INTERNATIONAL_EDITION
                MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK, MessageBoxOptions.None);
#else
                MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK, MessageBoxOptions.RtlReading);
#endif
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
            MessageBox.Show(EditionText.Get("TheApplicationClosedAfterAnUnexpectedErrorDetailsAreInTheLocalLog"),
                EditionText.Get("CommissionManagerInternationalEdition"), MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK,
#if INTERNATIONAL_EDITION
                MessageBoxOptions.None);
#else
                MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
#endif
    }
}
