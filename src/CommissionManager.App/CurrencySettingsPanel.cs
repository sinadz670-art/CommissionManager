using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using CommissionManager.Domain;
using CommissionManager.Infrastructure;
using FluentButton = Wpf.Ui.Controls.Button;

namespace CommissionManager.App;

internal sealed class CurrencySettingsPanel : StackPanel
{
    private readonly CurrencyPreferencesStore store;
    private readonly TextBox search = Entry("Search currencies");
    private readonly ComboBox currencies = new() { MinHeight = 34, DisplayMemberPath = nameof(CurrencyDefinition.Label) };
    private readonly CheckBox custom = new() { Content = "Use a custom currency", Margin = new Thickness(0, 8, 0, 8) };
    private readonly TextBox code = Entry("Currency code");
    private readonly TextBox name = Entry("Currency name");
    private readonly TextBox symbol = Entry("Currency symbol");
    private readonly TextBox decimals = Entry("Decimal places");
    private readonly StackPanel details = new();
    private readonly ComboBox positions = new() { ItemsSource = new[] { "Before amount", "After amount" } };
    private readonly ComboBox displays = new() { ItemsSource = new[] { "Currency symbol", "Currency code" } };
    private readonly TextBlock preview = new() { Margin = new Thickness(0, 7, 0, 9), TextWrapping = TextWrapping.Wrap };

    internal CurrencySettingsPanel(CurrencyPreferencesStore store)
    {
        this.store = store;
        Children.Add(Field("Search by code or name", search));
        Children.Add(Field("Currency", currencies));
        Children.Add(custom);
        details.Children.Add(Field("Code", code));
        details.Children.Add(Field("Name", name));
        details.Children.Add(Field("Symbol", symbol));
        details.Children.Add(Field("Decimal places (0–6)", decimals));
        Children.Add(details);
        var styles = new WrapPanel();
        styles.Children.Add(Field("Position", positions));
        styles.Children.Add(Field("Display", displays));
        Children.Add(styles);
        Children.Add(preview);

        search.TextChanged += (_, _) => Refresh();
        currencies.SelectionChanged += (_, _) =>
        {
            custom.IsChecked = currencies.SelectedItem is CurrencyDefinition selection &&
                !CurrencyCatalog.All.Any(x => x.Code == selection.Code);
            LoadCurrency();
        };
        custom.Checked += (_, _) => LoadCurrency();
        custom.Unchecked += (_, _) => LoadCurrency();
        foreach (var field in new[] { code, name, symbol, decimals }) field.TextChanged += (_, _) => Preview();
        positions.SelectionChanged += (_, _) => Preview();
        displays.SelectionChanged += (_, _) => Preview();
        Refresh();
        currencies.SelectedItem = currencies.Items.Cast<CurrencyDefinition>()
            .FirstOrDefault(x => x.Code == (store.Default ?? CurrencyCatalog.Suggested).Code);
        LoadCurrency();
    }

    internal void Save() => store.Save(Definition(), custom.IsChecked == true);

    private void Refresh()
    {
        string? current = (currencies.SelectedItem as CurrencyDefinition)?.Code ?? store.Default?.Code ?? "USD";
        string query = search.Text.Trim();
        var options = store.Options.Where(x => x.Label.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        currencies.ItemsSource = options;
        currencies.SelectedItem = options.FirstOrDefault(x => x.Code == current) ?? options.FirstOrDefault();
    }

    private void LoadCurrency()
    {
        var selected = currencies.SelectedItem as CurrencyDefinition;
        bool isCustom = selected is not null && !CurrencyCatalog.All.Any(x => x.Code == selected.Code);
        bool useCustom = custom.IsChecked == true;
        details.Visibility = useCustom ? Visibility.Visible : Visibility.Collapsed;
        code.Text = useCustom && isCustom ? selected!.Code : "";
        name.Text = useCustom && isCustom ? selected!.Name : "";
        symbol.Text = useCustom && isCustom ? selected!.Symbol : "";
        decimals.Text = useCustom && isCustom ? selected!.Decimals.ToString(System.Globalization.CultureInfo.InvariantCulture) : "2";
        positions.SelectedIndex = (int)(selected?.Placement ?? CurrencyPlacement.Before);
        displays.SelectedIndex = (int)(selected?.Display ?? CurrencyDisplay.Symbol);
        Preview();
    }

    private CurrencyDefinition Definition()
    {
        var selected = currencies.SelectedItem as CurrencyDefinition;
        if (custom.IsChecked == true)
        {
            if (!int.TryParse(decimals.Text, out int precision)) precision = -1;
            selected = new(code.Text.Trim().ToUpperInvariant(), name.Text.Trim(), symbol.Text.Trim(), precision);
        }
        if (selected is null) throw new BusinessException("Select a currency.");
        selected = selected with { Placement = (CurrencyPlacement)positions.SelectedIndex, Display = (CurrencyDisplay)displays.SelectedIndex };
        selected.Validate();
        return selected;
    }

    private void Preview()
    {
        try
        {
            var selected = Definition();
            preview.Text = $"Precision: {selected.Decimals} decimal places   ·   Preview: " +
                selected.Format(decimal.Round(12500.75m * selected.Scale, 0, MidpointRounding.AwayFromZero));
        }
        catch (BusinessException) { preview.Text = "Choose a currency or complete its custom definition."; }
    }

    internal static bool ConfigureFirstLaunch(CurrencyPreferencesStore store, string securityPath)
    {
        var window = new Window
        {
            Title = "Set up Commission Manager International", Width = 520, Height = 690, MinHeight = 400,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, FlowDirection = FlowDirection.LeftToRight,
            FontFamily = new FontFamily("Segoe UI")
        };
        var content = new StackPanel { Margin = new Thickness(23) };
        content.Children.Add(new TextBlock { Text = "Choose your default currency", FontSize = 23, FontWeight = FontWeights.SemiBold });
        content.Children.Add(new TextBlock
        {
            Text = "New periods use this currency. You can change the default later in Application Settings.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 12)
        });
        var panel = new CurrencySettingsPanel(store);
        content.Children.Add(panel);
        var password = new PasswordBox { MinHeight = 32 };
        var confirm = new PasswordBox { MinHeight = 32 };
        bool needsPassword = !File.Exists(securityPath);
        if (needsPassword)
        {
            AutomationProperties.SetName(password, "Create Base Settings password");
            AutomationProperties.SetName(confirm, "Confirm Base Settings password");
            content.Children.Add(Field("Create a Base Settings password", password));
            content.Children.Add(Field("Confirm password", confirm));
        }
        var error = new TextBlock { Foreground = Brushes.Firebrick, TextWrapping = TextWrapping.Wrap };
        content.Children.Add(error);
        var buttons = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        var save = new FluentButton { Content = "Continue", IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
        buttons.Children.Add(save);
        buttons.Children.Add(new FluentButton { Content = "Exit", IsCancel = true });
        content.Children.Add(buttons);
        save.Click += (_, _) =>
        {
            try
            {
                _ = panel.Definition();
                if (needsPassword && (password.Password.Length is < 8 or > 256 || password.Password != confirm.Password))
                    throw new BusinessException("Enter the same password in both fields. Use at least eight characters.");
                if (needsPassword && !File.Exists(securityPath))
                {
                    using var file = new FileStream(securityPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    JsonSerializer.Serialize(file, new { baseSettingsPassword = password.Password });
                }
                panel.Save();
                window.DialogResult = true;
            }
            catch (BusinessException ex) { error.Text = ex.Message; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Serilog.Log.Warning(ex, "Currency setup could not save preferences.");
                error.Text = "The local settings could not be saved.";
            }
        };
        window.Background = SystemColors.WindowBrush;
        window.Foreground = SystemColors.WindowTextBrush;
        var view = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = content };
        view.Background = SystemColors.WindowBrush;
        window.Content = view;
        return window.ShowDialog() == true;
    }

    private static TextBox Entry(string label)
    {
        var box = new TextBox { MinHeight = 32 };
        AutomationProperties.SetName(box, label);
        return box;
    }

    private static StackPanel Field(string label, UIElement child)
    {
        var field = new StackPanel { MinWidth = 140, Margin = new Thickness(0, 0, 10, 7) };
        field.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 3) });
        field.Children.Add(child);
        return field;
    }
}
