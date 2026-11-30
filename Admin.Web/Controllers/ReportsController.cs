using Admin.Web.Models.Dtos;
using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Web.Controllers;

[Authorize(Policy = AdminPolicies.CanViewReports)]
public class ReportsController(IReportService reports) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        ReportDataDto data = await reports.GetReportAsync(from, to, ct);
        return View(new ReportsViewModel { From = data.From, To = data.To, Summary = data.Summary });
    }

    [HttpGet]
    public async Task<IActionResult> Data(DateOnly? from, DateOnly? to, CancellationToken ct) =>
        Json(await reports.GetReportAsync(from, to, ct));
}
