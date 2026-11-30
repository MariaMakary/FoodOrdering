using Admin.Web.Data;
using Microsoft.EntityFrameworkCore;
using Shared.Contracts.Enums;

namespace Admin.Web.Repositories;

public class ReportRepository(AdminDbContext context) : IReportRepository
{
    public Task<List<ReportOrderRow>> GetOrdersAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default) =>
        context.Orders
            .AsNoTracking()
            .Where(o => o.PlacedAt >= fromUtc && o.PlacedAt < toUtc)
            .OrderBy(o => o.PlacedAt)
            .Select(o => new ReportOrderRow(o.Id, o.OrderNumber, o.CustomerName, o.PlacedAt, o.Status, o.PaymentStatus, o.Total))
            .ToListAsync(ct);

    public async Task<List<DishQuantityRow>> GetTopDishesAsync(DateTime fromUtc, DateTime toUtc, int count, CancellationToken ct = default)
    {
        var top = await context.OrderItems
            .AsNoTracking()
            .Where(i => i.Order.PlacedAt >= fromUtc && i.Order.PlacedAt < toUtc
                && i.Order.Status != OrderStatus.Cancelled
                && i.Order.Status != OrderStatus.Rejected)
            .GroupBy(i => i.Name)
            .Select(g => new { Name = g.Key, Quantity = g.Sum(i => i.Quantity) })
            .OrderByDescending(d => d.Quantity)
            .ThenBy(d => d.Name)
            .Take(count)
            .ToListAsync(ct);

        return top.Select(d => new DishQuantityRow(d.Name, d.Quantity)).ToList();
    }

    public Task<List<StatusChangeRow>> GetAcceptedAndReadyChangesAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default) =>
        context.OrderStatusHistory
            .AsNoTracking()
            .Where(h => h.Order.PlacedAt >= fromUtc && h.Order.PlacedAt < toUtc
                && (h.Status == OrderStatus.Accepted || h.Status == OrderStatus.Ready))
            .Select(h => new StatusChangeRow(h.OrderId, h.Status, h.ChangedAt))
            .ToListAsync(ct);
}
