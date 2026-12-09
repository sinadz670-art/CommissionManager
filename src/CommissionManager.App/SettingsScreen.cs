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

        var form = Stack();
        form.Children.Add(Text("Appearance and automatic backups", 17, true));
        var theme = Choice(Enum.GetValues<DisplayTheme>(), t => t switch
        {
            DisplayTheme.Light => "Light", DisplayTheme.Dark => "Dark", _ => "Use Windows setting"
        }, current.Theme);
        theme.SelectionChanged += (_, _) => vm.Editing();
        var automatic = new CheckBox { Content = "Daily backups", IsChecked = current.Automatic, Margin = new Thickness(0, 8, 12, 0) };
        automatic.Checked += (_, _) => vm.Editing();
        automatic.Unchecked += (_, _) => vm.Editing();
        var retention = NumberEntry("Number of daily backups", Num(current.Retention), width: 125);
        var directory = Entry("Backup folder", current.BackupFolder, true, 360);
        directory.FlowDirection = FlowDirection.LeftToRight;
        form.Children.Add(Toolbar(Field("Theme", theme), Field("Daily backups to keep", retention), automatic));
        form.Children.Add(Toolbar(Field("Backup folder", directory), Action("Select folder", () =>
        {
            var dialog = new OpenFolderDialog { Title = "Backup folder", InitialDirectory = Directory.Exists(directory.Text) ? directory.Text : null };
            if (dialog.ShowDialog(this) == true) directory.Text = dialog.FolderName;
        })));
        savePage = async () =>
        {
            if (string.IsNullOrWhiteSpace(directory.Text) || !Path.IsPathFullyQualified(directory.Text))
                throw new BusinessException("Enter an absolute path to the backup folder.");
            int keep = (int)Whole(retention, 3650);
            if (keep < 1) throw new BusinessException("Keep at least one daily backup.");
            var value = new Preferences(Selected<DisplayTheme>(theme), automatic.IsChecked == true, Path.GetFullPath(directory.Text), keep);
            Directory.CreateDirectory(value.BackupFolder);
            vm.Preferences.Save(value);
            backedUp = null;
            ApplyTheme();
            vm.Persisted("Application settings saved.");
            await Navigate(Screen.Settings, false);
        };
        form.Children.Add(Toolbar(Action("Save settings", savePage, true)));
        root.Children.Add(Surface(form));

        var restore = Stack();
        restore.Children.Add(Text("Manage backups", 17, true));
        var entries = await vm.Storage.Backups(current.BackupFolder);
        var table = Table(entries.Select(x => new BackupRow(x.Path, x.Modified, x.Bytes)).ToArray(),
            ("File", "Name"), ("Date", "Date"), ("Size (bytes)", "BytesLabel"));
        table.Height = 173;
        restore.Children.Add(Toolbar(Action("Create backup", async () =>
        {
            if (vm.Dirty) throw new BusinessException("Save the settings first.");
            var dialog = new OpenFolderDialog { Title = "Choose a backup destination", InitialDirectory = Directory.Exists(current.BackupFolder) ? current.BackupFolder : null };
            if (dialog.ShowDialog(this) != true) return;
            string file = await vm.Storage.Backup(dialog.FolderName);
            vm.Persisted($"Backup created · {file}");
            await Navigate(Screen.Settings, false);
        }, true), Action("Restore selected backup", async () =>
        {
            if (table.SelectedItem is not BackupRow row) throw new BusinessException("Select a backup from the table.");
            await Restore(row.File);
        }), Action("Choose file to restore", async () =>
        {
            var dialog = new OpenFileDialog { Title = "Select a backup file", CheckFileExists = true,
                Filter = "SQLite backup (*.db)|*.db|All files (*.*)|*.*" };
            if (dialog.ShowDialog(this) == true) await Restore(dialog.FileName);
        })));
        if (entries.Count == 0) restore.Children.Add(Secondary("No backups were found in the selected folder."));
        restore.Children.Add(table);
        root.Children.Add(Surface(restore));

        var about = Stack();
        about.Children.Add(Text("About Commission Manager", 17, true));
        about.Children.Add(Text($"App version   {EnglishDates.Digits(typeof(App).Assembly.GetName().Version?.ToString(3) ?? "")}"));
        about.Children.Add(Text($"Database size   {Num(database.Bytes)} bytes"));
        about.Children.Add(Text($"Schema version   {database.Migration}"));
        var path = Text(database.DatabasePath);
        path.FlowDirection = FlowDirection.LeftToRight;
        about.Children.Add(path);
        root.Children.Add(Surface(about));
        return Scroller(root);

        async Task Restore(string file)
        {
            if (vm.Dirty) throw new BusinessException("Save the settings first.");
            if (!Confirm("Replace your current data with this backup? A recovery copy will be saved first.")) return;
            await vm.Storage.Restore(file);
            periodId = sellerId = participantId = methodId = historySellerId = 0;
            creatingMethod = newSeller = newPeriod = performanceEdit = false;
            copyingMethod = null;
            vm.Persisted("Database restored.");
            await Navigate(Screen.Settings, false);
        }
    }

    private sealed record BackupRow(string File, DateTime Modified, long Bytes)
    {
        public string Name => Path.GetFileName(File);
        public string Date => EnglishDates.Date(DateOnly.FromDateTime(Modified));
        public string BytesLabel => Num(Bytes);
    }
}
