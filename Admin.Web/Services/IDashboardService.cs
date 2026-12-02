using Admin.Web.Models.ViewModels;

namespace Admin.Web.Services;

public interface IDashboardService
{
    Task<DashboardViewModel> GetDashboardAsync(string userRole, string? firstName, CancellationToken ct = default);
    Task<int> CountPendingAsync(CancellationToken ct = default);
}
