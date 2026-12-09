using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Reporting;
#if INTERNATIONAL_EDITION
using CommissionManager.Infrastructure;
#endif
using Serilog;

namespace CommissionManager.App;

public sealed partial class WorkspaceViewModel(ICommissionStore store, ILocalStorage storage, SellerWorkbook workbook,
#if INTERNATIONAL_EDITION
    PreferencesStore preferences, CurrencyPreferencesStore currencies) : ObservableObject
#else
    PreferencesStore preferences) : ObservableObject
#endif
{
    public ICommissionStore Store { get; } = store;
    public ILocalStorage Storage { get; } = storage;
    public SellerWorkbook Workbook { get; } = workbook;
    public PreferencesStore Preferences { get; } = preferences;
#if INTERNATIONAL_EDITION
    public CurrencyPreferencesStore Currencies { get; } = currencies;
#endif

    [ObservableProperty] private string title = EditionText.Get("Dashboard");
    [ObservableProperty] private string notice = EditionText.Get("Ready");
    [ObservableProperty] private bool busy;
    [ObservableProperty] private bool dirty;
    public event Action<string>? Error;

    public async Task Execute(Func<Task> action)
    {
        if (Busy) return;
        Busy = true;
        try { await action(); }
        catch (BusinessException e)
        {
            Log.Debug(e, "Business operation rejected");
            Notice = e.Message;
            Error?.Invoke(Notice);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Warning(e, "File operation failed");
            Notice = EditionText.Get("TheFileCouldNotBeAccessed");
            Error?.Invoke(Notice);
        }
        finally { Busy = false; }
    }

#if INTERNATIONAL_EDITION
    public void Persisted(string message = "Changes saved.")
#else
    public void Persisted(string message = "تغییرات در پایگاه داده ذخیره شد.")
#endif
    {
        Dirty = false;
        Notice = message;
    }

    public void Editing()
    {
        Dirty = true;
        Notice = EditionText.Get("UnsavedChanges");
    }
}
