using System.Reflection;
using System.Text.Json;
using Admin.Web.Controllers;
using Admin.Web.Models.Dtos;
using Admin.Web.Models.Identity;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Controllers;

public class ReportsControllerTests
{
    private readonly IReportService _reports = Substitute.For<IReportService>();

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

        IActionResult result = await new ReportsController(_reports).Data(from, to, CancellationToken.None);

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
}
