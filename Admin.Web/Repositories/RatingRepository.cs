using Admin.Web.Data;
using Admin.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Admin.Web.Repositories;

public class RatingRepository(AdminDbContext context) : IRatingRepository
{
    public Task<bool> OrderExistsAsync(Guid orderId, CancellationToken ct = default) =>
        context.Orders.AnyAsync(o => o.Id == orderId, ct);

    public Task<bool> ExistsAsync(Guid ratingId, CancellationToken ct = default) =>
        context.Ratings.AnyAsync(r => r.Id == ratingId, ct);

    public Task<bool> ExistsForDishAsync(Guid orderId, Guid menuItemId, CancellationToken ct = default) =>
        context.Ratings.AnyAsync(r => r.OrderId == orderId && r.MenuItemId == menuItemId, ct);

    public Task<int> CountAsync(Guid? dishId, int? stars, CancellationToken ct = default) =>
        Filtered(dishId, stars).CountAsync(ct);

    public Task<List<Rating>> GetPageAsync(Guid? dishId, int? stars, int skip, int take, CancellationToken ct = default) =>
        Filtered(dishId, stars)
            .Include(r => r.MenuItem)
            .OrderByDescending(r => r.RatedAt)
            .ThenBy(r => r.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);

    public Task<List<MenuItem>> GetRatedDishesAsync(CancellationToken ct = default) =>
        context.MenuItems
            .AsNoTracking()
            .Where(m => context.Ratings.Any(r => r.MenuItemId == m.Id))
            .OrderBy(m => m.Name)
            .ToListAsync(ct);

    public Task<MenuItem?> GetDishAsync(Guid dishId, CancellationToken ct = default) =>
        context.MenuItems.AsNoTracking().SingleOrDefaultAsync(m => m.Id == dishId, ct);

    public Task<Dictionary<int, int>> CountByStarsAsync(Guid dishId, CancellationToken ct = default) =>
        context.Ratings
            .Where(r => r.MenuItemId == dishId)
            .GroupBy(r => r.Stars)
            .Select(g => new { Stars = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Stars, x => x.Count, ct);

    public Task<List<Rating>> GetLatestCommentsAsync(Guid dishId, int count, CancellationToken ct = default) =>
        context.Ratings
            .AsNoTracking()
            .Include(r => r.MenuItem)
            .Where(r => r.MenuItemId == dishId && r.Comment != null && r.Comment.Trim() != "")
            .OrderByDescending(r => r.RatedAt)
            .Take(count)
            .ToListAsync(ct);

    public void Add(Rating rating) => context.Ratings.Add(rating);

    private IQueryable<Rating> Filtered(Guid? dishId, int? stars)
    {
        IQueryable<Rating> query = context.Ratings.AsNoTracking();

        if (dishId is not null)
        {
            query = query.Where(r => r.MenuItemId == dishId);
        }

        if (stars is not null)
        {
            query = query.Where(r => r.Stars == stars);
        }

        return query;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => context.SaveChangesAsync(ct);
}
