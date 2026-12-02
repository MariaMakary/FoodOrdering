using Admin.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Web.ViewComponents;

public class PendingOrdersBadgeViewComponent(IDashboardService dashboard) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        int pending = await dashboard.CountPendingAsync(HttpContext.RequestAborted);
        return View(pending);
    }
}
