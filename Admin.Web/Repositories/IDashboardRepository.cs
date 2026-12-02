using Admin.Web.Models.Entities;

namespace Admin.Web.Repositories;

public interface IDashboardRepository
{
    Task<int> CountPlacedBetweenAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);
    Task<decimal> SumPaidRevenueBetweenAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);
    Task<int> CountPendingAsync(CancellationToken ct = default);
    Task<double?> AverageStarsAsync(CancellationToken ct = default);
    Task<List<Order>> GetLatestAsync(int count, CancellationToken ct = default);
}
