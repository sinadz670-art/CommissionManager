using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using CommissionManager.Application;
using CommissionManager.Domain;
using CommissionManager.Reporting;
using Microsoft.Win32;

namespace CommissionManager.App;

public partial class MainWindow
{
    private async Task<UIElement> SellerReports()
    {
        var all = await vm.Store.Periods();
        var period = PickPeriod(all);
        var root = Stack();
        root.Children.Add(PeriodToolbar(all, period?.Id, Screen.SellerReport));
        if (period is null)
        {
            root.Children.Add(Secondary(EditionText.Get("AddSellerPerformanceToAPeriodToGenerateAReport")));
            return root;
        }
        PeriodReport report = await vm.Store.Report(period.Id);
        if (report.Sellers.Count == 0)
        {
            root.Children.Add(Secondary(EditionText.Get("NoSellersHaveBeenAddedToThisPeriod")));
            return root;
        }

        var seller = report.Sellers.FirstOrDefault(x => x.Seller.Id == participantId) ??
            report.Sellers.FirstOrDefault(x => x.Seller.SellerId == historySellerId) ?? report.Sellers[0];
        participantId = seller.Seller.Id;
        var options = Choice(report.Sellers.Select(x => x.Seller.Id), id =>
        {
            var s = report.Sellers.Single(x => x.Seller.Id == id).Seller;
            return $"{s.Name} · {s.Code}";
        }, seller.Seller.Id);
        root.Children.Add(Toolbar(Field(EditionText.Get("Seller"), options), Action(EditionText.Get("ShowSeller"), async () =>
        {
            participantId = Selected<long>(options);
            await Navigate(Screen.SellerReport, false);
        }), Action(EditionText.Get("ExportToExcel"), () => Export(seller), true)));
#if INTERNATIONAL_EDITION
        root.Children.Add(Secondary($"{EditionDates.Period(period)} · {State(period)} · Amounts in {period.Currency.Code}"));
#else
        root.Children.Add(Secondary($"{EditionDates.Period(period)} · {State(period)} · مبالغ به ریال"));
#endif
        if (seller.Components?.Any(x => x.Type == ComponentType.ProductSales) != true)
            root.Children.Add(Secondary(EditionText.Get("NoProductsInAssignedVersion")));
        foreach (var section in ReportLayout.Seller(seller)) root.Children.Add(Section(section));
        return Scroller(root);
    }

    private async Task<UIElement> Supervisor()
    {
        var periods = await vm.Store.Periods();
        var period = PickPeriod(periods);
        var heading = Stack();
        heading.Children.Add(PeriodToolbar(periods, period?.Id, Screen.Supervisor));
        if (period is null)
        {
            heading.Children.Add(Secondary(EditionText.Get("CreateAPeriodToViewSupervisorCommissions")));
            return heading;
        }
        PeriodReport report = await vm.Store.Report(period.Id);
        heading.Children.Add(Toolbar(Action(EditionText.Get("ExportToExcel"), () => Export(report), true)));
#if INTERNATIONAL_EDITION
        heading.Children.Add(Surface(Text($"Total supervisor commission   {Money(report.Period.Currency, report.Supervisor)}", 19, true)));
#else
        heading.Children.Add(Surface(Text($"جمع پورسانت مسئول فروش   {Num(report.Supervisor)} ریال", 19, true)));
#endif
        var layout = ReportLayout.Supervisor(report);
        var columns = layout.Rows[0].Select((cell, index) => (cell.Text, $"[{index}].Display")).ToArray();
        var grid = Table(layout.Rows.Skip(1).SkipLast(1).ToArray(), columns);
        var wrap = new FrameworkElementFactory(typeof(TextBlock));
        wrap.SetBinding(TextBlock.TextProperty, new Binding());
        wrap.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        var headingTemplate = new DataTemplate { VisualTree = wrap };
        for (int i = 0; i < grid.Columns.Count; i++)
        {
            var column = (DataGridTextColumn)grid.Columns[i];
            column.HeaderTemplate = headingTemplate;
            column.MinWidth = i switch { 0 or 2 => 125, 6 or 7 or 8 => 120, _ => 90 };
            var content = new Style(typeof(TextBlock), DataGridTextColumn.DefaultElementStyle);
            content.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
            if (i >= 4) content.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Right));
            column.ElementStyle = content;
        }
        grid.RowHeight = double.NaN;
        grid.MinRowHeight = 36;
        grid.SetCurrentValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
        grid.ColumnHeaderHeight = double.NaN;
        return WithHeader(heading, grid);
    }

    private async Task Export(SellerReport report)
        => await ExportWorkbook(EditionText.Get("SaveSellerReport"), vm.Workbook.DefaultName(report), path => vm.Workbook.Save(report, path));

    private async Task Export(PeriodReport report)
        => await ExportWorkbook(EditionText.Get("SaveSupervisorReport"), vm.Workbook.DefaultName(report), path => vm.Workbook.Save(report, path));

    private async Task ExportWorkbook(string title, string fileName, Action<string> save)
    {
        var dialog = new SaveFileDialog { Title = title, FileName = fileName,
            Filter = EditionText.Get("ExcelWorkbookXlsxXlsx"), DefaultExt = ".xlsx", AddExtension = true, OverwritePrompt = true };
        if (dialog.ShowDialog(this) != true) return;
        await Task.Run(() => save(dialog.FileName));
        vm.Notice = EditionText.Get("ExcelWorkbookSaved");
    }

    private PeriodDetails? PickPeriod(IReadOnlyList<PeriodDetails> periods)
    {
        var period = periods.FirstOrDefault(x => x.Id == periodId) ?? periods.FirstOrDefault();
        if (period is not null) periodId = period.Id;
        return period;
    }

    private static Border Section(ReportSection section)
    {
        var root = Stack();
        root.Children.Add(Heading(section.Title));
        var grid = new Grid { Margin = new Thickness(0, 9, 0, 0) };
        int columns = section.Rows.Max(x => x.Count);
        for (int i = 0; i < columns; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                MinWidth = i == 0 ? 165 : 105,
                Width = new GridLength(i == 0 ? 1.35 : 1, GridUnitType.Star)
            });
        for (int row = 0; row < section.Rows.Count; row++)
        {
            grid.RowDefinitions.Add(new RowDefinition { MinHeight = 39 });
            var values = section.Rows[row];
            for (int col = 0; col < values.Count; col++)
            {
                var cell = values[col];
                var label = Text(cell.Display, 14.5, cell.Achieved || col == 0 || (section.HasHeaders && row == 0));
#if INTERNATIONAL_EDITION
                if (cell.Value.HasValue) label.TextAlignment = TextAlignment.Right;
#endif
                var box = new Border { Child = label, Padding = new Thickness(9, 5, 9, 5), BorderThickness = new Thickness(0, 0, 0, 1) };
                box.SetResourceReference(Border.BorderBrushProperty, "ControlStrokeColorDefaultBrush");
                if (cell.Achieved)
                {
                    box.SetResourceReference(Border.BackgroundProperty, "AccentFillColorDefaultBrush");
                    label.SetResourceReference(TextBlock.ForegroundProperty, "TextOnAccentFillColorPrimaryBrush");
                }
                Grid.SetRow(box, row);
                Grid.SetColumn(box, col);
                grid.Children.Add(box);
            }
        }
        var horizontal = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = grid
        };
        grid.SetBinding(FrameworkElement.MinWidthProperty, new System.Windows.Data.Binding(nameof(ScrollViewer.ViewportWidth))
        {
            Source = horizontal
        });
        root.Children.Add(horizontal);
        return Surface(root);
    }
}
