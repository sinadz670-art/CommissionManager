using System.Windows;
using System.Windows.Controls;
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
            root.Children.Add(Secondary("با ثبت دوره و عملکرد فروشنده، گزارش اینجا نمایش داده می‌شود."));
            return root;
        }
        PeriodReport report = await vm.Store.Report(period.Id);
        if (report.Sellers.Count == 0)
        {
            root.Children.Add(Secondary("هنوز فروشنده‌ای در این دوره ثبت نشده است."));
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
        root.Children.Add(Toolbar(Field("فروشنده", options), Action("نمایش فروشنده", async () =>
        {
            participantId = Selected<long>(options);
            await Navigate(Screen.SellerReport, false);
        }), Action("خروجی اکسل", () => Export(seller), true)));
        root.Children.Add(Secondary($"{PersianDates.Period(period)} · {State(period)} · مبالغ به ریال"));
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
            heading.Children.Add(Secondary("برای مشاهده پورسانت مسئول فروش یک دوره ثبت کنید."));
            return heading;
        }
        PeriodReport report = await vm.Store.Report(period.Id);
        heading.Children.Add(Toolbar(Action("خروجی اکسل", () => Export(report), true)));
        heading.Children.Add(Surface(Text($"جمع پورسانت مسئول فروش   {Num(report.Supervisor)} ریال", 19, true)));
        var layout = ReportLayout.Supervisor(report);
        var columns = layout.Rows[0].Select((cell, index) => (cell.Text, $"[{index}].Display")).ToArray();
        var grid = Table(layout.Rows.Skip(1).SkipLast(1).ToArray(), columns);
        foreach (var column in grid.Columns) column.MinWidth = 103;
        return WithHeader(heading, grid);
    }

    private async Task Export(SellerReport report)
        => await ExportWorkbook("ذخیره گزارش فروشنده", vm.Workbook.DefaultName(report), path => vm.Workbook.Save(report, path));

    private async Task Export(PeriodReport report)
        => await ExportWorkbook("ذخیره گزارش مسئول فروش", vm.Workbook.DefaultName(report), path => vm.Workbook.Save(report, path));

    private async Task ExportWorkbook(string title, string fileName, Action<string> save)
    {
        var dialog = new SaveFileDialog { Title = title, FileName = fileName,
            Filter = "گزارش اکسل (*.xlsx)|*.xlsx", DefaultExt = ".xlsx", AddExtension = true, OverwritePrompt = true };
        if (dialog.ShowDialog(this) != true) return;
        await Task.Run(() => save(dialog.FileName));
        vm.Notice = "گزارش اکسل ذخیره شد.";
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
        root.Children.Add(Text(section.Title, 15, true));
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
            grid.RowDefinitions.Add(new RowDefinition { MinHeight = 33 });
            var values = section.Rows[row];
            for (int col = 0; col < values.Count; col++)
            {
                var cell = values[col];
                var label = Text(cell.Display, 12.5, cell.Achieved || col == 0 || (section.HasHeaders && row == 0));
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
