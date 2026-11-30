using Admin.Web.Models.Identity;
using Admin.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Web.Controllers;

public class DashboardController(IDashboardService dashboard) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        string role = AdminRoles.All.FirstOrDefault(User.IsInRole) ?? string.Empty;
        return View(await dashboard.GetDashboardAsync(role, ct));
    }
}
