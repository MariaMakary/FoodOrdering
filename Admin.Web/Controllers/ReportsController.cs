using Admin.Web.Models.Dtos;
using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Web.Controllers;

[Authorize(Policy = AdminPolicies.CanViewReports)]
public class ReportsController(IReportService reports, IReportExportService exports) : Controller
{
    [HttpGet]
    public async Task<IActionResult> ExportExcel(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        ExportFile file = await exports.ExportExcelAsync(from, to, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpGet]
    public async Task<IActionResult> ExportPdf(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        ExportFile file = await exports.ExportPdfAsync(from, to, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        ReportDataDto data = await reports.GetReportAsync(from, to, ct);
        DateOnly today = DateOnly.FromDateTime(reports.GetRestaurantNow());
        return View(new ReportsViewModel
        {
            From = data.From,
            To = data.To,
            Summary = data.Summary,
            Periods = ReportPeriods.For(today, data.From, data.To)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Data(DateOnly? from, DateOnly? to, CancellationToken ct) =>
        Json(await reports.GetReportAsync(from, to, ct));
}
