using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Input;
using CommissionManager.Domain;
using CommissionManager.Application;
using Wpf.Ui.Appearance;
using FluentWindow = Wpf.Ui.Controls.FluentWindow;
using ControlAppearance = Wpf.Ui.Controls.ControlAppearance;
using Button = Wpf.Ui.Controls.Button;
using TextBlock = System.Windows.Controls.TextBlock;
using TextBox = System.Windows.Controls.TextBox;

namespace CommissionManager.App;

public partial class MainWindow : FluentWindow
{
    private readonly WorkspaceViewModel vm;
    private readonly BaseSettingsAccess baseSettingsAccess;
    private readonly DispatcherTimer backups = new() { Interval = TimeSpan.FromMinutes(5) };
    private readonly List<Button> navigation = [];
    private Func<Task>? savePage;
    private long periodId;
    private long sellerId;
    private long methodId;
    private long participantId;
    private DateOnly? backedUp;
    private bool watchingTheme;
    private bool stoppingAfterFault;
    private Screen current;

    private enum Screen { Dashboard, Methods, Sellers, Periods, SellerReport, Supervisor, History, Settings }
    private static readonly (Screen Screen, string Label, string Icon)[] Pages =
    [
        (Screen.Dashboard, EditionText.Get("Dashboard"), "\uE80F"), (Screen.Methods, EditionText.Get("BaseSettings"), "\uE713"),
        (Screen.Sellers, EditionText.Get("SellerSettings"), "\uE716"), (Screen.Periods, EditionText.Get("SalesPeriods"), "\uE787"),
        (Screen.SellerReport, EditionText.Get("SellerPerformance"), "\uE9F9"), (Screen.Supervisor, EditionText.Get("SupervisorCommission"), "\uE8A7"),
        (Screen.History, EditionText.Get("History"), "\uE81C"), (Screen.Settings, EditionText.Get("ApplicationSettings"), "\uE115")
    ];

    public MainWindow(WorkspaceViewModel vm, BaseSettingsAccess baseSettingsAccess)
    {
        this.vm = vm;
        this.baseSettingsAccess = baseSettingsAccess;
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        DataContext = vm;
        vm.Error += message => Alert(message);
        foreach (var page in Pages)
        {
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            label.Children.Add(new TextBlock { Text = page.Icon, FontFamily = new FontFamily("Segoe MDL2 Assets"),
                Width = 26, FontSize = 15, VerticalAlignment = VerticalAlignment.Center });
            label.Children.Add(new TextBlock { Text = page.Label, TextWrapping = TextWrapping.Wrap, FontSize = 14, VerticalAlignment = VerticalAlignment.Center });
            var button = Action(label, () => Navigate(page.Screen));
            button.Margin = new Thickness(0, 0, 6, 5);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.Margin = new Thickness(0, 0, 0, 6);
            NavigationLabel(button, page.Label);
            navigation.Add(button);
            Nav.Children.Add(button);
        }
        try { vm.Preferences.Load(); }
        catch (Exception e) { Serilog.Log.Warning(e, "Could not read preferences"); vm.Notice = EditionText.Get("TheApplicationSettingsCouldNotBeRead"); }
        Loaded += async (_, _) =>
        {
            ApplyTheme();
            await vm.Execute(() => Navigate(Screen.Dashboard));
            backups.Start();
            await Daily();
        };
        backups.Tick += async (_, _) => await Daily();
        Closing += (_, e) =>
        {
            e.Cancel = !stoppingAfterFault && (vm.Busy || (vm.Dirty && !Discard()));
            if (!e.Cancel && watchingTheme) SystemThemeWatcher.UnWatch(this);
        };
        Closed += (_, _) => backups.Stop();
        InputBindings.Add(new KeyBinding(new AsyncRelayCommand(() => vm.Execute(() => savePage?.Invoke() ?? Task.CompletedTask)), Key.S, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new AsyncRelayCommand(() => vm.Execute(() => Navigate(current))), Key.F5, ModifierKeys.None));
        for (int i = 0; i < Pages.Length; i++)
        {
            Screen screen = Pages[i].Screen;
            InputBindings.Add(new KeyBinding(new AsyncRelayCommand(() => vm.Execute(() => Navigate(screen))),
                (Key)((int)Key.D1 + i), ModifierKeys.Alt));
        }
    }

    internal void StopAfterFault()
    {
        stoppingAfterFault = true;
        backups.Stop();
    }

    private async Task Navigate(Screen screen, bool confirm = true)
    {
        if (screen == Screen.Methods && current != Screen.Methods && !UnlockBaseSettings()) return;
        if (confirm && vm.Dirty && !Discard()) return;
        double? offset = current == screen && Body.Content is DependencyObject old
            ? FindPageScroller(old)?.VerticalOffset : null;
        vm.Dirty = false;
        current = screen;
        vm.Title = Pages.Single(x => x.Screen == screen).Label;
        for (int i = 0; i < Pages.Length; i++)
            navigation[i].Appearance = Pages[i].Screen == screen ? ControlAppearance.Primary : ControlAppearance.Secondary;
        savePage = null;
        Body.Content = screen switch
        {
            Screen.Dashboard => await Dashboard(),
            Screen.Methods => await Methods(),
            Screen.Sellers => await Sellers(),
            Screen.Periods => await Periods(),
            Screen.SellerReport => await SellerReports(),
            Screen.Supervisor => await Supervisor(),
            Screen.History => await History(),
            Screen.Settings => await Settings(),
            _ => throw new InvalidOperationException()
        };
        if (offset > 0 && Body.Content is FrameworkElement page)
            page.Loaded += (_, _) => FindPageScroller(page)?.ScrollToVerticalOffset(offset.Value);
    }

    private void ApplyTheme()
    {
        if (watchingTheme) SystemThemeWatcher.UnWatch(this);
        watchingTheme = false;
        if (vm.Preferences.Current.Theme == DisplayTheme.System)
        {
            ApplicationThemeManager.ApplySystemTheme();
            SystemThemeWatcher.Watch(this);
            watchingTheme = true;
        }
        else ApplicationThemeManager.Apply(vm.Preferences.Current.Theme == DisplayTheme.Dark ? ApplicationTheme.Dark : ApplicationTheme.Light);
    }

    private async Task Daily()
    {
        var settings = vm.Preferences.Current;
        var today = DateOnly.FromDateTime(DateTime.Now);
        if (vm.Busy || !settings.Automatic || backedUp == today) return;
        try
        {
            string? path = await vm.Storage.DailyBackup(settings.BackupFolder, settings.Retention, today);
            backedUp = today;
            if (path is not null && !vm.Dirty && !vm.Busy) vm.Notice = EditionText.Get("DailyBackupCreated");
        }
        catch (Exception e)
        {
            Serilog.Log.Error(e, "Automatic backup failed");
            if (!vm.Dirty) vm.Notice = EditionText.Get("DailyBackupFailedCheckTheBackupFolder");
        }
    }

    private bool Discard() => Confirm(EditionText.Get("DiscardUnsavedChanges"));
    private bool Confirm(string text) => System.Windows.MessageBox.Show(this, text, EditionText.Get("CommissionManagerInternationalEdition"), MessageBoxButton.YesNo,
#if INTERNATIONAL_EDITION
        MessageBoxImage.Question, MessageBoxResult.No, MessageBoxOptions.None) == MessageBoxResult.Yes;
#else
        MessageBoxImage.Question, MessageBoxResult.No, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign) == MessageBoxResult.Yes;
#endif
    private void Alert(string text) => System.Windows.MessageBox.Show(this, text, EditionText.Get("CommissionManagerInternationalEdition"), MessageBoxButton.OK,
#if INTERNATIONAL_EDITION
        MessageBoxImage.Information, MessageBoxResult.OK, MessageBoxOptions.None);
#else
        MessageBoxImage.Information, MessageBoxResult.OK, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
#endif

    private static void NavigationLabel(DependencyObject control, string label) => AutomationProperties.SetName(control, label);
    private Button Action(object content, Func<Task> work, bool primary = false) => new()
    {
        Content = content, Command = new AsyncRelayCommand(() => vm.Execute(work)),
        FontSize = 14, Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(0, 0, 7, 7),
        Appearance = primary ? ControlAppearance.Primary : ControlAppearance.Secondary, MinHeight = 37
    };
    private Button Action(object content, System.Action work, bool primary = false) =>
        Action(content, () => { work(); return Task.CompletedTask; }, primary);
    private static TextBlock Text(string value, double size = 14.5, bool bold = false) => new()
    {
        Text = value, FontSize = size, TextWrapping = TextWrapping.Wrap,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center
    };
    private static TextBlock Secondary(string value)
    {
        var block = Text(value, 13);
        block.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        return block;
    }
    private static TextBlock Heading(string value, double size = 17)
    {
        var heading = Text(value, size, true);
        heading.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
        heading.Margin = new Thickness(0, 0, 0, 10);
        return heading;
    }

    private static StackPanel Stack() => new() { Orientation = Orientation.Vertical };
    private static WrapPanel Toolbar(params UIElement[] controls)
    {
        var panel = new WrapPanel { Margin = new Thickness(0, 0, 0, 5) };
        foreach (var control in controls) panel.Children.Add(control);
        return panel;
    }
    private static ScrollViewer Scroller(UIElement content) => new PageScrollViewer()
    {
        Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 0, 8)
    };
    private static PageScrollViewer? FindPageScroller(DependencyObject element)
    {
        if (element is PageScrollViewer page) return page;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
        {
            if (FindPageScroller(VisualTreeHelper.GetChild(element, i)) is { } found) return found;
        }
        return null;
    }

    private static Border Surface(UIElement element, Thickness? padding = null) => new Border
    {
        Child = element, Padding = padding ?? new Thickness(18), CornerRadius = new CornerRadius(9),
        BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 9)
    }.ResourceColors();
    private TextBox Entry(string label, string value = "", bool track = true, double width = 196)
    {
        var entry = new TextBox { Text = value, MinWidth = 80, Width = width, FontSize = 15.5, MinHeight = 39,
            VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(7, 4, 7, 4) };
        NavigationLabel(entry, label);
        if (track) entry.TextChanged += (_, _) => vm.Editing();
        return entry;
    }
    private TextBox NumberEntry(string label, string value, bool fraction = false, double width = 196, bool track = true)
    {
        var box = Entry(label, value, track: false, width: width);
        NumericEntry.Attach(box, fraction);
        if (track) box.TextChanged += (_, _) => vm.Editing();
        return box;
    }

    private static FrameworkElement Field(string label, UIElement input)
    {
        var panel = Stack();
        panel.Margin = new Thickness(0, 0, 12, 11);
        var caption = Text(label, 14);
        caption.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
        caption.Margin = new Thickness(0, 0, 0, 5);
        if (input is FrameworkElement field && !double.IsNaN(field.Width)) caption.MaxWidth = field.Width;
        panel.Children.Add(caption);
        panel.Children.Add(input);
        return panel;
    }
    private static ComboBox Choice<T>(IEnumerable<T> items, Func<T, string> label, T? selected = default)
    {
        var choice = new ComboBox { FontSize = 15, MinHeight = 39, MinWidth = 123, MaxWidth = 400,
            DisplayMemberPath = nameof(Option<T>.Label), SelectedValuePath = nameof(Option<T>.Value) };
        choice.ItemsSource = items.Select(x => new Option<T>(x, label(x))).ToArray();
        choice.SelectedValue = selected;
        return choice;
    }
    private sealed record Option<T>(T Value, string Label);
#if INTERNATIONAL_EDITION
    private static T Selected<T>(ComboBox box, string message = "Select an option.") =>
#else
    private static T Selected<T>(ComboBox box, string message = "یک گزینه انتخاب کنید.") =>
#endif
        box.SelectedValue is T item ? item : throw new BusinessException(message);
    private static string YearLabel(int year) => EditionDates.Digits(year.ToString(CultureInfo.InvariantCulture));
#if INTERNATIONAL_EDITION
    private static string Money(CurrencyDefinition currency, decimal? value, bool explicitCode = false) =>
        value is decimal amount ? currency.Format(amount, explicitCode) : "—";

    private static long Minor(CurrencyDefinition currency, string text)
    {
        if (currency.TryMinor(text, out long amount)) return amount;
        throw new BusinessException($"Enter a nonnegative {currency.Code} amount with up to {currency.Decimals} decimal places, within the allowed range.");
    }

    private TextBox MoneyEntry(string label, CurrencyDefinition currency, long? amount) =>
        NumberEntry(label, amount is long value ? currency.Number(value) : "", fraction: currency.Decimals > 0);

#endif
    private static string Num(decimal? n) => n is decimal value ? EditionDates.Number(value) : "—";
    private static decimal ReadNumber(TextBox input) => ReadNumber(input.Text, AutomationProperties.GetName(input));

    private static decimal ReadNumber(string input, string label)
    {
        if (NumericInput.TryParse(input, out decimal result)) return result;
        throw new BusinessException($"{EditionText.Get("EnterAValidNumberFor")}{label}{EditionText.Get("LocalizedText")}");
    }
    private static long Whole(TextBox input, long max = FinancialLimits.MaxInput)
    {
        decimal value = ReadNumber(input);
        if (value < 0 || value > max || decimal.Truncate(value) != value)
#if INTERNATIONAL_EDITION
            throw new BusinessException($"{AutomationProperties.GetName(input)} must be a whole number within the allowed range.");
#else
            throw new BusinessException($"«{AutomationProperties.GetName(input)}» باید یک عدد صحیح در محدوده مجاز باشد.");
#endif
        return (long)value;
    }
    private static DataGrid Table(IEnumerable rows, params (string Label, string Property)[] cols)
    {
        var grid = new DataGrid
        {
            ItemsSource = rows, IsReadOnly = true, AutoGenerateColumns = false, CanUserAddRows = false,
            HeadersVisibility = DataGridHeadersVisibility.Column, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            SelectionMode = DataGridSelectionMode.Single, SelectionUnit = DataGridSelectionUnit.FullRow,
            EnableRowVirtualization = true, EnableColumnVirtualization = true, MinHeight = 96, FontSize = 14.5, RowHeight = 40
        };
        var heading = new FrameworkElementFactory(typeof(TextBlock));
        heading.SetBinding(TextBlock.TextProperty, new Binding());
        heading.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        heading.SetValue(TextBlock.PaddingProperty, new Thickness(0, 6, 0, 6));
        heading.SetValue(TextBlock.FontSizeProperty, 14.5);
        heading.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        var headerTemplate = new DataTemplate { VisualTree = heading };
        grid.ColumnHeaderHeight = double.NaN;
        VirtualizingPanel.SetIsVirtualizing(grid, true);
        VirtualizingPanel.SetVirtualizationMode(grid, VirtualizationMode.Recycling);
        foreach (var col in cols)
            grid.Columns.Add(new DataGridTextColumn { Header = col.Label, HeaderTemplate = headerTemplate, Binding = new Binding(col.Property), MinWidth = 100, Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        return grid;
    }
    private static DockPanel WithHeader(UIElement header, UIElement fill)
    {
        var panel = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        panel.Children.Add(header);
        panel.Children.Add(fill);
        return panel;
    }
    private static string State(PeriodDetails p) => p.Status == PeriodStatus.Finalized ? EditionText.Get("Finalized") : EditionText.Get("Draft");
    private static string State(SellerStatus status) => status switch
    {
        SellerStatus.Active => EditionText.Get("Active"), SellerStatus.Inactive => EditionText.Get("Inactive"), _ => EditionText.Get("Archived")
    };
}

internal static class ViewColors
{
    internal static Border ResourceColors(this Border border)
    {
        border.SetResourceReference(Border.BackgroundProperty, "LayerFillColorDefaultBrush");
        border.SetResourceReference(Border.BorderBrushProperty, "ControlStrokeColorDefaultBrush");
        return border;
    }
}
