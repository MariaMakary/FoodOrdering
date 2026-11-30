using Admin.Web.Models.Entities;
using Admin.Web.Models.ViewModels;
using Admin.Web.Options;
using Admin.Web.Repositories;
using Microsoft.Extensions.Options;

namespace Admin.Web.Services;

public class DashboardService(
    IDashboardRepository dashboard,
    IOptions<RestaurantOptions> restaurant,
    TimeProvider time) : IDashboardService
{
    public async Task<DashboardViewModel> GetDashboardAsync(string userRole, CancellationToken ct = default)
    {
        RestaurantDay today = RestaurantDay.Today(time, TimeZoneInfo.FindSystemTimeZoneById(restaurant.Value.TimeZone));
        List<Order> latest = await dashboard.GetLatestAsync(DashboardViewModel.LatestOrdersCount, ct);
        double? averageStars = await dashboard.AverageStarsAsync(ct);

        return new DashboardViewModel
        {
            Today = today.Date,
            TodayOrders = await dashboard.CountPlacedBetweenAsync(today.StartUtc, today.EndUtc, ct),
            TodayRevenue = await dashboard.SumPaidRevenueBetweenAsync(today.StartUtc, today.EndUtc, ct),
            PendingOrders = await dashboard.CountPendingAsync(ct),
            AverageRating = averageStars is null ? null : Math.Round(averageStars.Value, 1),
            LatestOrders = latest.Select(OrderDetailsMapping.ToRow).ToList(),
            UserRole = userRole
        };
    }
}
