using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using CommissionManager.Domain;
using Microsoft.Win32;

namespace CommissionManager.App;

public partial class MainWindow
{
    private async Task<UIElement> Settings()
    {
        var current = vm.Preferences.Current;
        var database = await vm.Storage.Information();
        var root = Stack();
#if INTERNATIONAL_EDITION

        var currency = Stack();
        currency.Children.Add(Text("Currency settings", 17, true));
        var currencyPanel = new CurrencySettingsPanel(vm.Currencies);
        currency.Children.Add(currencyPanel);
        currency.Children.Add(Secondary("Changing the default affects new periods and methods. Saved records retain their currency."));
        currency.Children.Add(Toolbar(Action("Save default currency", async () =>
        {
            if (vm.Dirty) throw new BusinessException("Save your other application settings first.");
            currencyPanel.Save();
            vm.Persisted("Default currency saved.");
            await Navigate(Screen.Settings, false);
        }, true)));
        root.Children.Add(Surface(currency));
#endif

        var form = Stack();
        form.Children.Add(Text(EditionText.Get("AppearanceAndAutomaticBackups"), 17, true));
        var theme = Choice(Enum.GetValues<DisplayTheme>(), t => t switch
        {
            DisplayTheme.Light => EditionText.Get("Light"), DisplayTheme.Dark => EditionText.Get("Dark"), _ => EditionText.Get("UseWindowsSetting")
        }, current.Theme);
        theme.SelectionChanged += (_, _) => vm.Editing();
        var automatic = new CheckBox { Content = EditionText.Get("DailyBackups"), IsChecked = current.Automatic, Margin = new Thickness(0, 8, 12, 0) };
        automatic.Checked += (_, _) => vm.Editing();
        automatic.Unchecked += (_, _) => vm.Editing();
        var retention = NumberEntry(EditionText.Get("NumberOfDailyBackups"), Num(current.Retention), width: 125);
        var directory = Entry(EditionText.Get("BackupFolder"), current.BackupFolder, true, 360);
        directory.FlowDirection = FlowDirection.LeftToRight;
        form.Children.Add(Toolbar(Field(EditionText.Get("Theme"), theme), Field(EditionText.Get("DailyBackupsToKeep"), retention), automatic));
        form.Children.Add(Toolbar(Field(EditionText.Get("BackupFolder"), directory), Action(EditionText.Get("SelectFolder"), () =>
        {
            var dialog = new OpenFolderDialog { Title = EditionText.Get("BackupFolder_37ca2975"), InitialDirectory = Directory.Exists(directory.Text) ? directory.Text : null };
            if (dialog.ShowDialog(this) == true) directory.Text = dialog.FolderName;
        })));
        savePage = async () =>
        {
            if (string.IsNullOrWhiteSpace(directory.Text) || !Path.IsPathFullyQualified(directory.Text))
                throw new BusinessException(EditionText.Get("EnterAnAbsolutePathToTheBackupFolder"));
            int keep = (int)Whole(retention, 3650);
            if (keep < 1) throw new BusinessException(EditionText.Get("KeepAtLeastOneDailyBackup"));
            var value = new Preferences(Selected<DisplayTheme>(theme), automatic.IsChecked == true, Path.GetFullPath(directory.Text), keep);
            Directory.CreateDirectory(value.BackupFolder);
            vm.Preferences.Save(value);
            backedUp = null;
            ApplyTheme();
            vm.Persisted(EditionText.Get("ApplicationSettingsSaved"));
            await Navigate(Screen.Settings, false);
        };
        form.Children.Add(Toolbar(Action(EditionText.Get("SaveSettings"), savePage, true)));
        root.Children.Add(Surface(form));

        var restore = Stack();
        restore.Children.Add(Text(EditionText.Get("ManageBackups"), 17, true));
        var entries = await vm.Storage.Backups(current.BackupFolder);
        var table = Table(entries.Select(x => new BackupRow(x.Path, x.Modified, x.Bytes)).ToArray(),
            (EditionText.Get("File"), "Name"), (EditionText.Get("Date"), "Date"), (EditionText.Get("SizeBytes"), "BytesLabel"));
        table.Height = 173;
        restore.Children.Add(Toolbar(Action(EditionText.Get("CreateBackup"), async () =>
        {
            if (vm.Dirty) throw new BusinessException(EditionText.Get("SaveTheSettingsFirst"));
            var dialog = new OpenFolderDialog { Title = EditionText.Get("ChooseABackupDestination"), InitialDirectory = Directory.Exists(current.BackupFolder) ? current.BackupFolder : null };
            if (dialog.ShowDialog(this) != true) return;
            string file = await vm.Storage.Backup(dialog.FolderName);
            vm.Persisted($"{EditionText.Get("BackupCreated")}{file}");
            await Navigate(Screen.Settings, false);
        }, true), Action(EditionText.Get("RestoreSelectedBackup"), async () =>
        {
            if (table.SelectedItem is not BackupRow row) throw new BusinessException(EditionText.Get("SelectABackupFromTheTable"));
            await Restore(row.File);
        }), Action(EditionText.Get("ChooseFileToRestore"), async () =>
        {
            var dialog = new OpenFileDialog { Title = EditionText.Get("SelectABackupFile"), CheckFileExists = true,
                Filter = EditionText.Get("SQLiteBackupDbDbAllFiles") };
            if (dialog.ShowDialog(this) == true) await Restore(dialog.FileName);
        })));
        if (entries.Count == 0) restore.Children.Add(Secondary(EditionText.Get("NoBackupsWereFoundInTheSelectedFolder")));
        restore.Children.Add(table);
        root.Children.Add(Surface(restore));

        var about = Stack();
        about.Children.Add(Text(EditionText.Get("AboutCommissionManager"), 17, true));
        about.Children.Add(Text($"{EditionText.Get("AppVersion")}{EditionDates.Digits(typeof(App).Assembly.GetName().Version?.ToString(3) ?? "")}"));
        about.Children.Add(Text($"{EditionText.Get("DatabaseSize")}{Num(database.Bytes)}{EditionText.Get("Bytes")}"));
        about.Children.Add(Text($"{EditionText.Get("SchemaVersion")}{database.Migration}"));
        var path = Text(database.DatabasePath);
        path.FlowDirection = FlowDirection.LeftToRight;
        about.Children.Add(path);
        root.Children.Add(Surface(about));
        return Scroller(root);

        async Task Restore(string file)
        {
            if (vm.Dirty) throw new BusinessException(EditionText.Get("SaveTheSettingsFirst"));
            if (!Confirm(EditionText.Get("ReplaceYourCurrentDataWithThisBackupARecoveryCopyWillBeSavedFirst"))) return;
            await vm.Storage.Restore(file);
            periodId = sellerId = participantId = methodId = historySellerId = 0;
            creatingMethod = newSeller = newPeriod = performanceEdit = false;
            copyingMethod = null;
            vm.Persisted(EditionText.Get("DatabaseRestored"));
            await Navigate(Screen.Settings, false);
        }
    }

    private sealed record BackupRow(string File, DateTime Modified, long Bytes)
    {
        public string Name => Path.GetFileName(File);
        public string Date => EditionDates.Date(DateOnly.FromDateTime(Modified));
        public string BytesLabel => Num(Bytes);
    }
}
