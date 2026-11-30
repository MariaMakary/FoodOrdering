using Admin.Web.Models.ViewModels;

namespace Admin.Web.Services;

public interface IDashboardService
{
    Task<DashboardViewModel> GetDashboardAsync(string userRole, CancellationToken ct = default);
}
