using System.Reflection;
using System.Text.Json;
using Admin.Web.Controllers;
using Admin.Web.Models.Dtos;
using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Controllers;

public class ReportsControllerTests
{
    private readonly IReportService _reports = Substitute.For<IReportService>();
    private readonly IReportExportService _exports = Substitute.For<IReportExportService>();

    [Fact]
    public async Task ExportExcel_ShouldReturnTheWorkbookAsADownload()
    {
        var from = new DateOnly(2026, 11, 1);
        var to = new DateOnly(2026, 11, 30);
        var file = new ExportFile([1, 2, 3], ReportExportService.ExcelContentType, "report-2026-11-01-to-2026-11-30.xlsx");
        _exports.ExportExcelAsync(from, to, Arg.Any<CancellationToken>()).Returns(file);

        IActionResult result = await new ReportsController(_reports, _exports).ExportExcel(from, to, CancellationToken.None);

        FileContentResult download = result.ShouldBeOfType<FileContentResult>();
        download.FileContents.ShouldBe(file.Content);
        download.ContentType.ShouldBe(ReportExportService.ExcelContentType);
        download.FileDownloadName.ShouldBe("report-2026-11-01-to-2026-11-30.xlsx");
    }

    [Fact]
    public async Task ExportPdf_ShouldReturnThePdfAsADownload()
    {
        var file = new ExportFile([1], ReportExportService.PdfContentType, "report-2026-11-01-to-2026-11-30.pdf");
        _exports.ExportPdfAsync(null, null, Arg.Any<CancellationToken>()).Returns(file);

        IActionResult result = await new ReportsController(_reports, _exports).ExportPdf(null, null, CancellationToken.None);

        FileContentResult download = result.ShouldBeOfType<FileContentResult>();
        download.ContentType.ShouldBe("application/pdf");
        download.FileDownloadName.ShouldBe("report-2026-11-01-to-2026-11-30.pdf");
    }

    [Fact]
    public void ReportsController_ShouldOnlyLetAdminsAndManagersIn()
    {
        typeof(ReportsController).GetCustomAttribute<AuthorizeAttribute>().ShouldNotBeNull()
            .Policy.ShouldBe(AdminPolicies.CanViewReports);
    }

    [Fact]
    public async Task Data_ShouldReturnTheReportAsJsonInTheAgreedShape()
    {
        var from = new DateOnly(2026, 11, 1);
        var to = new DateOnly(2026, 11, 2);
        _reports.GetReportAsync(from, to, Arg.Any<CancellationToken>()).Returns(new ReportDataDto
        {
            From = from,
            To = to,
            Summary = new ReportSummaryDto { TotalOrders = 3, Revenue = 30m },
            OrdersPerDay = new ChartSeriesDto<int> { Labels = ["2026-11-01", "2026-11-02"], Values = [1, 2] }
        });

        IActionResult result = await new ReportsController(_reports, _exports).Data(from, to, CancellationToken.None);

        object? value = result.ShouldBeOfType<JsonResult>().Value;
        string json = JsonSerializer.Serialize(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        json.ShouldContain("\"from\":\"2026-11-01\"");
        json.ShouldContain("\"summary\":{\"totalOrders\":3,\"revenue\":30");
        json.ShouldContain("\"ordersPerDay\":{\"labels\":[\"2026-11-01\",\"2026-11-02\"],\"values\":[1,2]}");
        json.ShouldContain("\"ordersPerHour\"");
        json.ShouldContain("\"topDishes\"");
        json.ShouldContain("\"revenuePerDay\"");
        json.ShouldContain("\"ordersByStatus\"");
    }

    [Fact]
    public async Task Index_ShouldShowTheServicePage_WhenOpened()
    {
        var page = new ReportsViewModel { From = new DateOnly(2026, 11, 26), To = new DateOnly(2026, 12, 2) };
        _reports.GetPageAsync(null, null, Arg.Any<CancellationToken>()).Returns(page);

        IActionResult result = await new ReportsController(_reports, _exports).Index(null, null, CancellationToken.None);

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeSameAs(page);
    }
}
