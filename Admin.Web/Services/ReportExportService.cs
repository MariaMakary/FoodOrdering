using System.Globalization;
using Admin.Web.Models.Dtos;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Admin.Web.Services;

public class ReportExportService(IReportService reports) : IReportExportService
{
    public const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string PdfContentType = "application/pdf";
    public const string SummarySheet = "Summary";
    public const string OrdersSheet = "Orders";
    public const string TopDishesSheet = "Top dishes";

    private const string DateFormat = "yyyy-MM-dd";
    private const string MoneyFormat = "0.00";

    public async Task<ExportFile> ExportExcelAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        ReportExportDto export = await reports.GetExportAsync(from, to, ct);
        ReportDataDto report = export.Report;

        using var workbook = new XLWorkbook();
        IXLWorksheet summary = workbook.Worksheets.Add(SummarySheet);
        WriteHeader(summary, "Measure", "Value");
        int row = 2;
        foreach ((string label, XLCellValue value) in SummaryRows(report))
        {
            summary.Cell(row, 1).Value = label;
            summary.Cell(row, 2).Value = value;
            row++;
        }

        IXLWorksheet orders = workbook.Worksheets.Add(OrdersSheet);
        WriteHeader(orders, "Order", "Placed (local time)", "Customer", "Status", "Payment", "Total");
        row = 2;
        foreach (ReportOrderLineDto order in export.Orders)
        {
            orders.Cell(row, 1).Value = order.OrderNumber;
            orders.Cell(row, 2).Value = order.PlacedAtLocal;
            orders.Cell(row, 2).Style.DateFormat.Format = "yyyy-mm-dd hh:mm";
            orders.Cell(row, 3).Value = order.CustomerName;
            orders.Cell(row, 4).Value = order.Status.ToString();
            orders.Cell(row, 5).Value = order.PaymentStatus.ToString();
            orders.Cell(row, 6).Value = order.Total;
            orders.Cell(row, 6).Style.NumberFormat.Format = MoneyFormat;
            row++;
        }

        IXLWorksheet dishes = workbook.Worksheets.Add(TopDishesSheet);
        WriteHeader(dishes, "Dish", "Quantity sold");
        for (int i = 0; i < report.TopDishes.Labels.Count; i++)
        {
            dishes.Cell(i + 2, 1).Value = report.TopDishes.Labels[i];
            dishes.Cell(i + 2, 2).Value = report.TopDishes.Values[i];
        }

        foreach (IXLWorksheet sheet in workbook.Worksheets)
        {
            sheet.Columns().AdjustToContents();
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return new ExportFile(stream.ToArray(), ExcelContentType, FileName(report, "xlsx"));
    }

    public async Task<ExportFile> ExportPdfAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        ReportDataDto report = (await reports.GetExportAsync(from, to, ct)).Report;

        byte[] pdf = Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(text => text.FontSize(10));

            page.Header().Column(header =>
            {
                header.Item().Text("Wasel · Sales report").FontSize(20).Bold();
                header.Item().Text($"{Day(report.From)} to {Day(report.To)} (restaurant time)").FontColor(Colors.Grey.Darken1);
            });

            page.Content().PaddingVertical(16).Column(content =>
            {
                content.Spacing(18);
                content.Item().Element(c => TwoColumnTable(c, "Summary", "Value",
                    SummaryRows(report).Select(r => (r.Label, ShowValue(r.Value)))));
                content.Item().Element(c => TwoColumnTable(c, "Top dishes", "Quantity sold",
                    report.TopDishes.Labels.Zip(report.TopDishes.Values, (name, quantity) => (name, quantity.ToString(CultureInfo.InvariantCulture)))));
                content.Item().Element(c => TwoColumnTable(c, "Status", "Orders",
                    report.OrdersByStatus.Labels.Zip(report.OrdersByStatus.Values, (status, count) => (status, count.ToString(CultureInfo.InvariantCulture)))
                        .Where(r => r.Item2 != "0")));
                content.Item().Element(c => TwoColumnTable(c, "Day", "Orders · revenue",
                    report.OrdersPerDay.Labels.Select((day, i) =>
                        (day, $"{report.OrdersPerDay.Values[i]} · ${report.RevenuePerDay.Values[i].ToString(MoneyFormat, CultureInfo.InvariantCulture)}"))));
            });

            page.Footer().AlignCenter().Text(text =>
            {
                text.Span("Page ");
                text.CurrentPageNumber();
                text.Span(" of ");
                text.TotalPages();
            });
        })).GeneratePdf();

        return new ExportFile(pdf, PdfContentType, FileName(report, "pdf"));
    }

    public static string FileName(ReportDataDto report, string extension) =>
        $"report-{Day(report.From)}-to-{Day(report.To)}.{extension}";

    private static IEnumerable<(string Label, XLCellValue Value)> SummaryRows(ReportDataDto report)
    {
        ReportSummaryDto summary = report.Summary;
        yield return ("From", Day(report.From));
        yield return ("To", Day(report.To));
        yield return ("Total orders", summary.TotalOrders);
        yield return ("Revenue (paid, delivered)", summary.Revenue);
        yield return ("Average order value", summary.AverageOrderValue);
        yield return ("Average prep time (minutes)", summary.AveragePrepMinutes is null ? "-" : summary.AveragePrepMinutes.Value);
        yield return ("Cancellation rate", Math.Round(summary.CancellationRate * 100, 1) + "%");
    }

    private static string ShowValue(XLCellValue value) => value.Type switch
    {
        XLDataType.Number => value.GetNumber().ToString("0.##", CultureInfo.InvariantCulture),
        _ => value.ToString(CultureInfo.InvariantCulture)
    };

    private static void WriteHeader(IXLWorksheet sheet, params string[] titles)
    {
        for (int i = 0; i < titles.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = titles[i];
        }

        sheet.Row(1).Style.Font.Bold = true;
    }

    private static void TwoColumnTable(IContainer container, string left, string right, IEnumerable<(string Left, string Right)> rows)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.RelativeColumn(2);
            });

            table.Header(header =>
            {
                header.Cell().BorderBottom(1).PaddingBottom(4).Text(left).Bold();
                header.Cell().BorderBottom(1).PaddingBottom(4).AlignRight().Text(right).Bold();
            });

            foreach ((string cellLeft, string cellRight) in rows)
            {
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(3).Text(cellLeft);
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(3).AlignRight().Text(cellRight);
            }
        });
    }

    private static string Day(DateOnly day) => day.ToString(DateFormat, CultureInfo.InvariantCulture);
}
