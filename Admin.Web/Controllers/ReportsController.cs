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
    public async Task<IActionResult> Index(DateOnly? from, DateOnly? to, CancellationToken ct) =>
        View(await reports.GetPageAsync(from, to, ct));

    [HttpGet]
    public async Task<IActionResult> Data(DateOnly? from, DateOnly? to, CancellationToken ct) =>
        Json(await reports.GetReportAsync(from, to, ct));
}
