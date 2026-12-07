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
        string raw = $"{report.Seller.Name} - {period.Year:0000}-{period.Month:00} - {period.Campaign} - v{period.Revision}";
        char[] invalid = Path.GetInvalidFileNameChars();
        string name = string.Concat(raw.Select(x => invalid.Contains(x) ? '-' : x)).Trim();
        return name[..Math.Min(name.Length, 160)] + ".xlsx";
    }

    public void Save(SellerReport report, string output)
    {
        string path = Path.GetFullPath(output);
        string directory = Path.GetDirectoryName(path)!;
        string temporary = Path.Combine(directory, $".commission-{Guid.NewGuid():N}.xlsx");
        try
        {
            using var workbook = new XLWorkbook();
            workbook.Properties.Title = "گزارش عملکرد فروشنده";
            workbook.Properties.Subject = report.Period.Campaign;
            var sheet = workbook.Worksheets.Add("گزارش فروشنده");
            sheet.RightToLeft = true;
            sheet.Style.Font.SetFontName("Vazirmatn").Font.SetFontSize(11);
            sheet.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            sheet.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            sheet.ShowGridLines = false;
            var sections = ReportLayout.Seller(report);
            int width = Math.Max(4, sections.SelectMany(x => x.Rows).Max(x => x.Count));
            sheet.Column(1).Width = 32;
            sheet.Columns(2, width).Width = 24;
            sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
            sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            sheet.PageSetup.PagesWide = Math.Max(1, (width + 6) / 7);
            sheet.PageSetup.PagesTall = 0;
            sheet.PageSetup.SetRowsToRepeatAtTop(1, 2);
            sheet.PageSetup.SetColumnsToRepeatAtLeft(1, 1);
            string status = report.Period.Status == PeriodStatus.Draft ? "پیش‌نویس" : "نهایی";
            Banner(sheet, 1, width, $"گزارش عملکرد {report.Seller.Name} · {status}", "#173956", 17, 35);
            Banner(sheet, 2, width, $"{PersianDates.Period(report.Period)}  |  واحد پرداخت {report.Policy.CurrencyLabel}", "#285472", 11, 26);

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
                Banner(sheet, row++, width, "مقادیر خارج از دقت عددی اکسل به صورت متن دقیق ثبت شده‌اند.", "#FFF2CE", 11, 24, false);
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
        cell.Style.NumberFormat.Format = input.Format == CellFormat.Percentage ? "0.############%" : "#,##0.############";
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
