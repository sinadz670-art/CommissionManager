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

        var form = Stack();
        form.Children.Add(Text("ظاهر و پشتیبان‌گیری خودکار", 17, true));
        var theme = Choice(Enum.GetValues<DisplayTheme>(), t => t switch
        {
            DisplayTheme.Light => "روشن", DisplayTheme.Dark => "تیره", _ => "مطابق ویندوز"
        }, current.Theme);
        theme.SelectionChanged += (_, _) => vm.Editing();
        var automatic = new CheckBox { Content = "پشتیبان‌گیری روزانه", IsChecked = current.Automatic, Margin = new Thickness(0, 8, 12, 0) };
        automatic.Checked += (_, _) => vm.Editing();
        automatic.Unchecked += (_, _) => vm.Editing();
        var retention = NumberEntry("تعداد پشتیبان روزانه", Num(current.Retention), width: 125);
        var directory = Entry("مسیر پشتیبان‌گیری", current.BackupFolder, true, 360);
        directory.FlowDirection = FlowDirection.LeftToRight;
        form.Children.Add(Toolbar(Field("پوسته", theme), Field("نگهداری نسخه‌های روزانه", retention), automatic));
        form.Children.Add(Toolbar(Field("مسیر پشتیبان‌گیری", directory), Action("انتخاب پوشه", () =>
        {
            var dialog = new OpenFolderDialog { Title = "پوشه پشتیبان", InitialDirectory = Directory.Exists(directory.Text) ? directory.Text : null };
            if (dialog.ShowDialog(this) == true) directory.Text = dialog.FolderName;
        })));
        savePage = async () =>
        {
            if (string.IsNullOrWhiteSpace(directory.Text) || !Path.IsPathFullyQualified(directory.Text))
                throw new BusinessException("مسیر پوشه پشتیبان باید کامل باشد.");
            int keep = (int)Whole(retention, 3650);
            if (keep < 1) throw new BusinessException("حداقل یک پشتیبان روزانه باید نگهداری شود.");
            var value = new Preferences(Selected<DisplayTheme>(theme), automatic.IsChecked == true, Path.GetFullPath(directory.Text), keep);
            Directory.CreateDirectory(value.BackupFolder);
            vm.Preferences.Save(value);
            backedUp = null;
            ApplyTheme();
            vm.Persisted("تنظیمات برنامه ذخیره شد.");
            await Navigate(Screen.Settings, false);
        };
        form.Children.Add(Toolbar(Action("ذخیره تنظیمات", savePage, true)));
        root.Children.Add(Surface(form));

        var restore = Stack();
        restore.Children.Add(Text("مدیریت پشتیبان", 17, true));
        var entries = await vm.Storage.Backups(current.BackupFolder);
        var table = Table(entries.Select(x => new BackupRow(x.Path, x.Modified, x.Bytes)).ToArray(),
            ("فایل", "Name"), ("تاریخ", "Date"), ("حجم (بایت)", "BytesLabel"));
        table.Height = 173;
        restore.Children.Add(Toolbar(Action("پشتیبان دستی", async () =>
        {
            if (vm.Dirty) throw new BusinessException("ابتدا تنظیمات را ذخیره کنید.");
            var dialog = new OpenFolderDialog { Title = "مقصد پشتیبان دستی", InitialDirectory = Directory.Exists(current.BackupFolder) ? current.BackupFolder : null };
            if (dialog.ShowDialog(this) != true) return;
            string file = await vm.Storage.Backup(dialog.FolderName);
            vm.Persisted($"پشتیبان ایجاد شد · {file}");
            await Navigate(Screen.Settings, false);
        }, true), Action("بازیابی پشتیبان انتخاب‌شده", async () =>
        {
            if (table.SelectedItem is not BackupRow row) throw new BusinessException("یک پشتیبان از جدول انتخاب کنید.");
            await Restore(row.File);
        }), Action("انتخاب فایل برای بازیابی", async () =>
        {
            var dialog = new OpenFileDialog { Title = "انتخاب فایل پشتیبان", CheckFileExists = true,
                Filter = "پشتیبان SQLite (*.db)|*.db|همه فایل‌ها (*.*)|*.*" };
            if (dialog.ShowDialog(this) == true) await Restore(dialog.FileName);
        })));
        if (entries.Count == 0) restore.Children.Add(Secondary("در پوشه انتخابی نسخه پشتیبان ثبت نشده است."));
        restore.Children.Add(table);
        root.Children.Add(Surface(restore));

        var about = Stack();
        about.Children.Add(Text("درباره مدیریت پورسانت", 17, true));
        about.Children.Add(Text($"نسخه برنامه   {PersianDates.Digits(typeof(App).Assembly.GetName().Version?.ToString(3) ?? "")}"));
        about.Children.Add(Text($"حجم پایگاه داده   {Num(database.Bytes)} بایت"));
        about.Children.Add(Text($"نسخه ساختار   {database.Migration}"));
        var path = Text(database.DatabasePath);
        path.FlowDirection = FlowDirection.LeftToRight;
        about.Children.Add(path);
        root.Children.Add(Surface(about));
        return Scroller(root);

        async Task Restore(string file)
        {
            if (vm.Dirty) throw new BusinessException("ابتدا تنظیمات را ذخیره کنید.");
            if (!Confirm("پشتیبان انتخابی جایگزین داده‌های فعلی شود؟ قبل از جایگزینی، یک پشتیبان حفاظتی ثبت می‌شود.")) return;
            await vm.Storage.Restore(file);
            periodId = sellerId = participantId = methodId = historySellerId = 0;
            creatingMethod = newSeller = newPeriod = performanceEdit = false;
            copyingMethod = null;
            vm.Persisted("بازیابی پایگاه داده انجام شد.");
            await Navigate(Screen.Settings, false);
        }
    }

    private sealed record BackupRow(string File, DateTime Modified, long Bytes)
    {
        public string Name => Path.GetFileName(File);
        public string Date => PersianDates.Date(DateOnly.FromDateTime(Modified));
        public string BytesLabel => Num(Bytes);
    }
}
