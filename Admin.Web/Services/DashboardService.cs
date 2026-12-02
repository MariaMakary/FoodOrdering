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
    public async Task<DashboardViewModel> GetDashboardAsync(string userRole, string? firstName, CancellationToken ct = default)
    {
        string timeZoneId = restaurant.Value.TimeZone;
        TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        RestaurantDay today = RestaurantDay.Today(time, zone);
        int localHour = RestaurantDay.LocalHourOf(time.GetUtcNow().UtcDateTime, zone);
        List<Order> latest = await dashboard.GetLatestAsync(DashboardViewModel.LatestOrdersCount, ct);
        double? averageStars = await dashboard.AverageStarsAsync(ct);
        int pending = await dashboard.CountPendingAsync(ct);

        return new DashboardViewModel
        {
            Today = today.Date,
            Greeting = DashboardTexts.GreetingFor(localHour, firstName),
            DateLine = DashboardTexts.DateLineOf(today.Date, DashboardTexts.PlaceOf(timeZoneId)),
            TodayOrders = await dashboard.CountPlacedBetweenAsync(today.StartUtc, today.EndUtc, ct),
            TodayRevenue = await dashboard.SumPaidRevenueBetweenAsync(today.StartUtc, today.EndUtc, ct),
            PendingOrders = pending,
            PendingText = DashboardTexts.PendingTextOf(pending),
            AverageRating = averageStars is null ? null : Math.Round(averageStars.Value, 1),
            LatestOrders = latest.Select(order => new DashboardOrderViewModel
            {
                Id = order.Id,
                OrderNumber = order.OrderNumber,
                CustomerName = order.CustomerName,
                PlacedAtLocal = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(order.PlacedAt, DateTimeKind.Utc), zone)),
                Total = order.Total,
                Status = order.Status
            }).ToList(),
            UserRole = userRole
        };
    }

    public Task<int> CountPendingAsync(CancellationToken ct = default) => dashboard.CountPendingAsync(ct);
}
