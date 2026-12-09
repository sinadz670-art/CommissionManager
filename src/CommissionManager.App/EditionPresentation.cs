using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using CommissionManager.Domain;

namespace CommissionManager.App;

public static class EditionPresentation
{
    public static XmlLanguage Language => XmlLanguage.GetLanguage(EditionProfile.UiCultureName);
    public static FlowDirection Direction => EditionProfile.IsInternational ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
    public static FontFamily Font { get; } = new(EditionProfile.IsInternational
        ? "Segoe UI" : "pack://application:,,,/Assets/#Vazirmatn");
    public static string CommissionManagerInternationalEdition => EditionText.Get("CommissionManagerInternationalEdition");
    public static string CommissionManager => EditionText.Get("CommissionManager");
    public static string InternationalEdition => EditionText.Get("InternationalEdition");
    public static string LocalDatabase => EditionText.Get("LocalDatabase");
}
