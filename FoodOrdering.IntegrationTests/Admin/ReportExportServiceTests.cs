using System.Text;
using Admin.Web.Data;
using Admin.Web.Models.Dtos;
using Admin.Web.Models.Entities;
using Admin.Web.Options;
using Admin.Web.Repositories;
using Admin.Web.Services;
using ClosedXML.Excel;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;
using Shared.Contracts.Enums;
using Shouldly;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(PostgresCollection.Name)]
public class ReportExportServiceTests
{
    private static readonly DateOnly First = new(2026, 11, 1);
    private static readonly DateOnly Last = new(2026, 11, 3);
    private readonly PostgresFixture _postgres;

    public ReportExportServiceTests(PostgresFixture postgres)
    {
        _postgres = postgres;
        QuestPDF.Settings.License = LicenseType.Community;
    }

    [Fact]
    public async Task ExportExcelAsync_ShouldWriteThreeSheetsWhoseNumbersMatchTheReport()
    {
        string connectionString = await SeedAsync();
        await using AdminDbContext context = _postgres.NewDbContext<AdminDbContext>(connectionString);
        ReportService reports = NewReportService(context);
        ReportDataDto expected = await reports.GetReportAsync(First, Last);

        ExportFile file = await new ReportExportService(reports).ExportExcelAsync(First, Last);

        file.FileName.ShouldBe("report-2026-11-01-to-2026-11-03.xlsx");
        file.ContentType.ShouldBe(ReportExportService.ExcelContentType);
        using var workbook = new XLWorkbook(new MemoryStream(file.Content));
        workbook.Worksheets.Select(w => w.Name).ShouldBe(["Summary", "Orders", "Top dishes"]);

        IXLWorksheet summary = workbook.Worksheet("Summary");
        summary.Cell(1, 1).Style.Font.Bold.ShouldBeTrue();
        SummaryValue(summary, "Total orders").GetNumber().ShouldBe(expected.Summary.TotalOrders);
        ((decimal)SummaryValue(summary, "Revenue (paid, delivered)").GetNumber()).ShouldBe(expected.Summary.Revenue);
        ((decimal)SummaryValue(summary, "Average order value").GetNumber()).ShouldBe(expected.Summary.AverageOrderValue);
        SummaryValue(summary, "Cancellation rate").GetText().ShouldBe("50%");

        IXLWorksheet orders = workbook.Worksheet("Orders");
        orders.Cell(1, 1).GetString().ShouldBe("Order");
        orders.RowsUsed().Count().ShouldBe(1 + expected.Summary.TotalOrders);
        orders.Cell(2, 1).GetString().ShouldBe("FO-5001");
        orders.Cell(2, 2).GetDateTime().ShouldBe(new DateTime(2026, 11, 1, 12, 30, 0, DateTimeKind.Unspecified));
        orders.Column(6).CellsUsed().Skip(1).Sum(c => c.GetValue<decimal>()).ShouldBe(45.00m);
        orders.Cell(3, 4).GetString().ShouldBe("Cancelled");

        IXLWorksheet dishes = workbook.Worksheet("Top dishes");
        dishes.Cell(2, 1).GetString().ShouldBe(expected.TopDishes.Labels[0]);
        dishes.Cell(2, 2).GetValue<int>().ShouldBe(expected.TopDishes.Values[0]);
    }

    [Fact]
    public async Task ExportPdfAsync_ShouldProduceAPdfFileForTheRange()
    {
        string connectionString = await SeedAsync();
        await using AdminDbContext context = _postgres.NewDbContext<AdminDbContext>(connectionString);

        ExportFile file = await new ReportExportService(NewReportService(context)).ExportPdfAsync(First, Last);

        file.FileName.ShouldBe("report-2026-11-01-to-2026-11-03.pdf");
        file.ContentType.ShouldBe("application/pdf");
        Encoding.ASCII.GetString(file.Content, 0, 5).ShouldBe("%PDF-");
        file.Content.Length.ShouldBeGreaterThan(1000);
    }

    [Fact]
    public async Task Exports_ShouldStillProduceFiles_WhenTheRangeHasNoOrders()
    {
        string connectionString = await _postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using AdminDbContext context = _postgres.NewDbContext<AdminDbContext>(connectionString);
        var exports = new ReportExportService(NewReportService(context));

        ExportFile excel = await exports.ExportExcelAsync(First, Last);
        ExportFile pdf = await exports.ExportPdfAsync(First, Last);

        using var workbook = new XLWorkbook(new MemoryStream(excel.Content));
        SummaryValue(workbook.Worksheet("Summary"), "Total orders").GetNumber().ShouldBe(0);
        workbook.Worksheet("Orders").RowsUsed().Count().ShouldBe(1);
        Encoding.ASCII.GetString(pdf.Content, 0, 5).ShouldBe("%PDF-");
    }

    private async Task<string> SeedAsync()
    {
        string connectionString = await _postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using AdminDbContext seed = _postgres.NewDbContext<AdminDbContext>(connectionString);
        Guid dish = await AdminOrderSeed.AddMenuItemAsync(seed);
        await OrderAsync(seed, "FO-5001", new DateTime(2026, 11, 1, 10, 30, 0, DateTimeKind.Utc), OrderStatus.Delivered, PaymentStatus.Paid, 30.00m, dish);
        await OrderAsync(seed, "FO-5002", new DateTime(2026, 11, 2, 17, 0, 0, DateTimeKind.Utc), OrderStatus.Cancelled, PaymentStatus.Unpaid, 15.00m, dish);
        return connectionString;
    }

    private static ReportService NewReportService(AdminDbContext context) =>
        new(
            new ReportRepository(context),
            MsOptions.Create(new RestaurantOptions { TimeZone = "Asia/Beirut" }),
            TimeProvider.System);

    private static XLCellValue SummaryValue(IXLWorksheet summary, string label) =>
        summary.Column(1).CellsUsed().Single(c => c.GetString() == label).CellRight().Value;

    private static async Task OrderAsync(
        AdminDbContext context,
        string orderNumber,
        DateTime placedAt,
        OrderStatus status,
        PaymentStatus paymentStatus,
        decimal total,
        Guid menuItemId)
    {
        Order order = await AdminOrderSeed.AddOrderAsync(context, status);
        await context.Orders.Where(o => o.Id == order.Id).ExecuteUpdateAsync(s => s
            .SetProperty(o => o.OrderNumber, orderNumber)
            .SetProperty(o => o.PlacedAt, placedAt)
            .SetProperty(o => o.PaymentStatus, paymentStatus)
            .SetProperty(o => o.Total, total));
        context.OrderItems.Add(new OrderItem
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            MenuItemId = menuItemId,
            Name = "Chicken Burger",
            UnitPrice = 15m,
            Quantity = 2
        });
        await context.SaveChangesAsync();
    }
}
