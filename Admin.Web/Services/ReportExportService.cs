using System.Globalization;
using Admin.Web.Models.Dtos;
using Admin.Web.Reports.Pdf;
using ClosedXML.Excel;
using QuestPDF.Fluent;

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

        byte[] pdf = new ReportDocument(report, reports.GetRestaurantNow()).GeneratePdf();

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

    private static void WriteHeader(IXLWorksheet sheet, params string[] titles)
    {
        for (int i = 0; i < titles.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = titles[i];
        }

        sheet.Row(1).Style.Font.Bold = true;
    }

    private static string Day(DateOnly day) => day.ToString(DateFormat, CultureInfo.InvariantCulture);
}
