using Client.Web.Data;
using Client.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Shared.Contracts.Enums;

namespace Client.Web.Repositories;

public class RecommendationRepository(ClientDbContext context) : IRecommendationRepository
{
    public async Task<CustomerOrderHistory> GetOrderHistoryAsync(Guid customerId, int orderCount, CancellationToken ct = default)
    {
        Guid? latestOrderId = await context.Orders
            .AsNoTracking()
            .Where(o => o.CustomerId == customerId)
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Select(o => (Guid?)o.Id)
            .FirstOrDefaultAsync(ct);
        if (latestOrderId is null)
        {
            return CustomerOrderHistory.Empty;
        }

        List<string> dishNames = await context.Orders
            .AsNoTracking()
            .Where(o => o.CustomerId == customerId && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Rejected)
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Take(orderCount)
            .SelectMany(o => o.Items.Select(i => i.Name))
            .ToListAsync(ct);

        return new CustomerOrderHistory(latestOrderId, dishNames);
    }

    public Task<List<MenuItem>> GetAvailableDishesAsync(CancellationToken ct = default) =>
        context.MenuItems
            .AsNoTracking()
            .Include(m => m.Category)
            .Where(m => m.IsAvailable && !m.IsDeleted)
            .OrderBy(m => m.Category.SortOrder)
            .ThenBy(m => m.Name)
            .ToListAsync(ct);

    public Task<List<Guid>> GetMostOrderedDishIdsAsync(int count, CancellationToken ct = default) =>
        context.MenuItems
            .AsNoTracking()
            .Where(m => m.IsAvailable && !m.IsDeleted)
            .Select(m => new
            {
                m.Id,
                m.Name,
                Ordered = context.OrderItems
                    .Where(i => i.MenuItemId == m.Id && i.Order.Status != OrderStatus.Cancelled && i.Order.Status != OrderStatus.Rejected)
                    .Sum(i => (int?)i.Quantity) ?? 0
            })
            .OrderByDescending(m => m.Ordered)
            .ThenBy(m => m.Name)
            .Take(count)
            .Select(m => m.Id)
            .ToListAsync(ct);
}
