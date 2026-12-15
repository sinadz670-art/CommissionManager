using System.Windows.Controls;
using System.Windows.Automation;
using CommissionManager.Domain;

namespace CommissionManager.App;

public partial class MainWindow
{
    private sealed class StandardEditor(MethodComponent rule, TextBox amount, TextBox? rate)
    {
        public MethodComponent Rule { get; } = rule;
        public TextBox Amount { get; } = amount;
        public TextBox? Rate { get; } = rate;
        public bool Reset { get; set; }
        public (string Amount, string? Rate) InitialText { get; set; } = (amount.Text, rate?.Text);
        public bool Changed => InitialText != (Amount.Text, Rate?.Text);
    }

    private StandardEditor CreateStandardEditor(MethodComponent rule, ComponentStandard? value
#if INTERNATIONAL_EDITION
        , CurrencyDefinition currency
#endif
        )
    {
        bool sales = rule.Type == ComponentType.PeriodCommission;
        string label = StandardAmountLabel(rule
#if INTERNATIONAL_EDITION
            , currency
#endif
        );
        long? amount = sales ? value?.SalesTarget : value?.Reward;
        var editor = new StandardEditor(rule,
#if INTERNATIONAL_EDITION
            MoneyEntry(label, currency, amount),
#else
            NumberEntry(label, amount is long n ? Num(n) : ""),
#endif
            sales ? NumberEntry(EditionText.Get("StandardCommissionRate"), value?.Rate is decimal rate ? Num(rate) : "", fraction: true) : null);
        if (rule.Type == ComponentType.ProductSales)
            AutomationProperties.SetAutomationId(editor.Amount, $"product-standard-{rule.Id}");
        return editor;
    }

    private static string StandardAmountLabel(MethodComponent rule
#if INTERNATIONAL_EDITION
        , CurrencyDefinition currency
#endif
        ) => string.Format(EditionText.Get(rule.Type switch
        {
            ComponentType.PeriodCommission => "DefaultStandardSales",
            ComponentType.ProductSales => "StandardProductRewardAmount",
            _ => "DefaultStandardReward"
        }),
#if INTERNATIONAL_EDITION
        currency.Code);
#else
        "ریال");
#endif

    private static ComponentStandard? ReadStandard(StandardEditor? entry, bool optional
#if INTERNATIONAL_EDITION
        , CurrencyDefinition currency
#endif
        )
    {
        if (entry is null || optional && string.IsNullOrWhiteSpace(entry.Amount.Text)
            && string.IsNullOrWhiteSpace(entry.Rate?.Text)) return null;
#if INTERNATIONAL_EDITION
        long amount = Minor(currency, entry.Amount.Text);
#else
        long amount = Whole(entry.Amount);
#endif
        return entry.Rate is TextBox rate
            ? new ComponentStandard(entry.Rule.Id, amount, ReadNumber(rate))
            : new ComponentStandard(entry.Rule.Id, Reward: amount);
    }

    private static WrapPanel StandardFields(StandardEditor entry
#if INTERNATIONAL_EDITION
        , CurrencyDefinition currency
#endif
        )
    {
        var line = Toolbar(Field(StandardAmountLabel(entry.Rule
#if INTERNATIONAL_EDITION
            , currency
#endif
        ), entry.Amount));
        if (entry.Rate is not null) line.Children.Add(Field(EditionText.Get("StandardCommissionRate"), entry.Rate));
        return line;
    }
}
