using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Reporting;
using Serilog;

namespace CommissionManager.App;

public sealed partial class WorkspaceViewModel(ICommissionStore store, ILocalStorage storage, SellerWorkbook workbook,
    PreferencesStore preferences) : ObservableObject
{
    public ICommissionStore Store { get; } = store;
    public ILocalStorage Storage { get; } = storage;
    public SellerWorkbook Workbook { get; } = workbook;
    public PreferencesStore Preferences { get; } = preferences;

    [ObservableProperty] private string title = "داشبورد";
    [ObservableProperty] private string notice = "آماده";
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
            Notice = "دسترسی به فایل امکان‌پذیر نیست.";
            Error?.Invoke(Notice);
        }
        finally { Busy = false; }
    }

    public void Persisted(string message = "تغییرات در پایگاه داده ذخیره شد.")
    {
        Dirty = false;
        Notice = message;
    }

    public void Editing()
    {
        Dirty = true;
        Notice = "تغییرات ذخیره‌نشده";
    }
}
