using Admin.Web.Data;
using Admin.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Shared.Contracts.Enums;

namespace Admin.Web.Repositories;

public class OrderRepository(AdminDbContext context) : IOrderRepository
{
    public Task<bool> ExistsAsync(Guid orderId, CancellationToken ct = default) =>
        context.Orders.AnyAsync(o => o.Id == orderId, ct);

    public Task<Order?> GetOrderAsync(Guid orderId, CancellationToken ct = default) =>
        context.Orders.SingleOrDefaultAsync(o => o.Id == orderId, ct);

    public Task<OrderStatusHistory?> GetLatestStatusChangeAsync(Guid orderId, OrderStatus status, CancellationToken ct = default) =>
        context.OrderStatusHistory
            .AsNoTracking()
            .Where(h => h.OrderId == orderId && h.Status == status)
            .OrderByDescending(h => h.ChangedAt)
            .FirstOrDefaultAsync(ct);

    public Task<List<Order>> GetActiveAsync(IReadOnlyCollection<OrderStatus> activeStatuses, CancellationToken ct = default) =>
        context.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .ThenInclude(i => i.Extras)
            .Where(o => activeStatuses.Contains(o.Status))
            .OrderBy(o => o.PlacedAt)
            .ToListAsync(ct);

    public Task<int> CountPendingAsync(CancellationToken ct = default) =>
        context.Orders.CountAsync(o => o.Status == OrderStatus.Placed, ct);

    public Task<int> CountHistoryAsync(OrderHistoryFilter filter, CancellationToken ct = default) =>
        Filtered(filter).CountAsync(ct);

    public Task<List<Order>> GetHistoryPageAsync(OrderHistoryFilter filter, int skip, int take, CancellationToken ct = default) =>
        Filtered(filter)
            .OrderByDescending(o => o.PlacedAt)
            .ThenByDescending(o => o.OrderNumber)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);

    public Task<Order?> GetDetailsAsync(Guid orderId, CancellationToken ct = default) =>
        context.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(o => o.Items).ThenInclude(i => i.Extras)
            .Include(o => o.Payment)
            .Include(o => o.StatusHistory).ThenInclude(h => h.ChangedByUser)
            .SingleOrDefaultAsync(o => o.Id == orderId, ct);

    public void Add(Order order) => context.Orders.Add(order);

    private IQueryable<Order> Filtered(OrderHistoryFilter filter)
    {
        IQueryable<Order> query = context.Orders.AsNoTracking();

        if (filter.Status is not null)
        {
            query = query.Where(o => o.Status == filter.Status);
        }

        if (filter.PlacedFromUtc is not null)
        {
            query = query.Where(o => o.PlacedAt >= filter.PlacedFromUtc);
        }

        if (filter.PlacedBeforeUtc is not null)
        {
            query = query.Where(o => o.PlacedAt < filter.PlacedBeforeUtc);
        }

        if (filter.Search is not null)
        {
            string pattern = "%" + EscapeLike(filter.Search) + "%";
            query = query.Where(o => EF.Functions.ILike(o.OrderNumber, pattern) || EF.Functions.ILike(o.CustomerName, pattern));
        }

        return query;
    }

    private static string EscapeLike(string text) =>
        text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

    public void AddHistory(OrderStatusHistory history) => context.OrderStatusHistory.Add(history);

    public Task SaveChangesAsync(CancellationToken ct = default) => context.SaveChangesAsync(ct);

    public async Task<bool> TrySaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await context.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            context.ChangeTracker.Clear();
            return false;
        }
    }
}
