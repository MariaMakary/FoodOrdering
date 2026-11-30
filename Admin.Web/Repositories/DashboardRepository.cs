using Admin.Web.Data;
using Admin.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Shared.Contracts.Enums;

namespace Admin.Web.Repositories;

public class DashboardRepository(AdminDbContext context) : IDashboardRepository
{
    public Task<int> CountPlacedBetweenAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default) =>
        context.Orders.CountAsync(o => o.PlacedAt >= fromUtc && o.PlacedAt < toUtc, ct);

    public async Task<decimal> SumPaidRevenueBetweenAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default) =>
        await context.Orders
            .Where(o => o.PlacedAt >= fromUtc && o.PlacedAt < toUtc
                && o.PaymentStatus == PaymentStatus.Paid
                && o.Status != OrderStatus.Rejected
                && o.Status != OrderStatus.Cancelled)
            .SumAsync(o => (decimal?)o.Total, ct) ?? 0m;

    public Task<int> CountPendingAsync(CancellationToken ct = default) =>
        context.Orders.CountAsync(o => o.Status == OrderStatus.Placed, ct);

    public Task<double?> AverageStarsAsync(CancellationToken ct = default) =>
        context.Ratings.AverageAsync(r => (double?)r.Stars, ct);

    public Task<List<Order>> GetLatestAsync(int count, CancellationToken ct = default) =>
        context.Orders
            .AsNoTracking()
            .OrderByDescending(o => o.PlacedAt)
            .Take(count)
            .ToListAsync(ct);
}
