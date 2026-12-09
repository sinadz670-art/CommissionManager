using System.Globalization;
using ClosedXML.Excel;
using CommissionManager.Application;
using CommissionManager.Domain;

namespace CommissionManager.Reporting;

public sealed class SellerWorkbook
{
    public string DefaultName(SellerReport report)
    {
        var period = report.Period;
        return FileName($"{report.Seller.Name} - {period.Year:0000}-{period.Month:00} - {period.Campaign} - v{period.Revision}");
    }

    public string DefaultName(PeriodReport report) =>
        FileName($"{EditionText.Get("SupervisorCommission_50b67fc3")}{report.Period.Year:0000}-{report.Period.Month:00} - {report.Period.Campaign} - v{report.Period.Revision}");

    private static string FileName(string raw)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string name = string.Concat(raw.Select(x => invalid.Contains(x) ? '-' : x)).Trim();
        return name[..Math.Min(name.Length, 160)] + ".xlsx";
    }

    public void Save(SellerReport report, string output) =>
        Write(output, EditionText.Get("SellerPerformanceReport"), EditionText.Get("SellerReport"), $"{EditionText.Get("PerformanceReportFor")}{report.Seller.Name}", report.Period,
#if INTERNATIONAL_EDITION
            report.Period.Currency.Code, ReportLayout.Seller(report));
#else
            report.Policy.CurrencyLabel, ReportLayout.Seller(report));
#endif

    public void Save(PeriodReport report, string output) =>
        Write(output, EditionText.Get("SupervisorCommission_0910ff8d"), EditionText.Get("SupervisorCommission_0910ff8d"), EditionText.Get("SupervisorCommissionReport"), report.Period,
#if INTERNATIONAL_EDITION
            report.Period.Currency.Code, [ReportLayout.Supervisor(report)]);
#else
            "ریال", [ReportLayout.Supervisor(report)]);
#endif

    private static void Write(string output, string title, string sheetName, string headline, PeriodDetails period,
        string currency, IReadOnlyList<ReportSection> sections)
    {
        string path = Path.GetFullPath(output);
        string directory = Path.GetDirectoryName(path)!;
        string temporary = Path.Combine(directory, $".commission-{Guid.NewGuid():N}.xlsx");
        try
        {
            using var workbook = new XLWorkbook();
            workbook.Properties.Title = title;
            workbook.Properties.Subject = period.Campaign;
            var sheet = workbook.Worksheets.Add(sheetName);
#if INTERNATIONAL_EDITION
            sheet.RightToLeft = false;
#else
            sheet.RightToLeft = true;
#endif
#if INTERNATIONAL_EDITION
            sheet.Style.Font.SetFontName("Segoe UI").Font.SetFontSize(11);
#else
            sheet.Style.Font.SetFontName("Vazirmatn").Font.SetFontSize(11);
#endif
            sheet.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
#if INTERNATIONAL_EDITION
            sheet.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
#else
            sheet.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
#endif
            sheet.ShowGridLines = false;
            int width = Math.Max(4, sections.SelectMany(x => x.Rows).Max(x => x.Count));
            sheet.Column(1).Width = 32;
            sheet.Columns(2, width).Width = 24;
            sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
            sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            sheet.PageSetup.PagesWide = Math.Max(1, (width + 6) / 7);
            sheet.PageSetup.PagesTall = 0;
            sheet.PageSetup.SetRowsToRepeatAtTop(1, 2);
            sheet.PageSetup.SetColumnsToRepeatAtLeft(1, 1);
            string status = period.Status == PeriodStatus.Draft ? EditionText.Get("Draft") : EditionText.Get("Finalized");
            Banner(sheet, 1, width, $"{headline} · {status}", "#173956", 17, 35);
            Banner(sheet, 2, width, $"{EditionDates.Period(period)}  |  {EditionDates.Date(period.Start)}{EditionText.Get("To")}{EditionDates.Date(period.End)}{EditionText.Get("Version_32d9b565")}{EditionDates.Number(period.Revision)}{EditionText.Get("Currency")}{currency}", "#285472", 11, 26);

            int row = 4;
            bool containsExactText = false;
            foreach (var section in sections)
            {
                Banner(sheet, row++, width, section.Title, "#E4EFF6", 12, 26, false);
                for (int i = 0; i < section.Rows.Count; i++)
                {
                    sheet.Row(row).Height = 24;
                    for (int j = 0; j < section.Rows[i].Count; j++)
                    {
                        var input = section.Rows[i][j];
                        var cell = sheet.Cell(row, j + 1);
                        containsExactText |= Set(cell, input);
                        if (input.Achieved)
                        {
                            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#D1F4E9");
                            cell.Style.Font.FontColor = XLColor.FromHtml("#064D3A");
                        }
                        else if (i % 2 == 0)
                            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#F2F6F9");
                        cell.Style.Font.Bold = input.Achieved || (section.HasHeaders && i == 0) || j == 0;
                        cell.Style.Alignment.WrapText = true;
                    }
                    row++;
                }
                row++;
            }
            if (containsExactText)
                Banner(sheet, row++, width, EditionText.Get("AmountsBeyondExcelSNumericPrecisionAreStoredAsExactText"), "#FFF2CE", 11, 24, false);
            sheet.PageSetup.PrintAreas.Add(1, 1, row - 1, width);
            workbook.SaveAs(temporary);
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    private static bool Set(IXLCell cell, ReportCell input)
    {
        if (input.Value is not decimal value)
        {
            cell.Value = input.Text;
            return false;
        }

        decimal numeric = input.Format == CellFormat.Percentage ? value / 100 : value;
        double excel = (double)numeric;
        if (!decimal.TryParse(excel.ToString("G15", CultureInfo.InvariantCulture), NumberStyles.Float,
            CultureInfo.InvariantCulture, out decimal roundTrip) || roundTrip != numeric)
        {
            cell.Value = input.Display;
            return true;
        }

        cell.Value = excel;
#if INTERNATIONAL_EDITION
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        cell.Style.NumberFormat.Format = input.Currency is { } currency
            ? $"\"{currency.Code} \"#,##0" + (currency.Decimals == 0 ? "" : "." + new string('0', currency.Decimals))
            : input.Format == CellFormat.Percentage ? "0.############%" : "#,##0.############";
#else
        cell.Style.NumberFormat.Format = input.Format == CellFormat.Percentage ? "0.############%" : "#,##0.############";
#endif
        return false;
    }

    private static void Banner(IXLWorksheet sheet, int row, int width, string text, string background, double size, double height, bool inverse = true)
    {
        var range = sheet.Range(row, 1, row, width).Merge();
        range.FirstCell().Value = text;
        range.Style.Fill.BackgroundColor = XLColor.FromHtml(background);
        range.Style.Font.FontColor = XLColor.FromHtml(inverse ? "#FFFFFF" : "#173956");
        range.Style.Font.Bold = true;
        range.Style.Font.FontSize = size;
        sheet.Row(row).Height = height;
    }
}
