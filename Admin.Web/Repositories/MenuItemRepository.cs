using Admin.Web.Data;
using Admin.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Admin.Web.Repositories;

public class MenuItemRepository(AdminDbContext context) : IMenuItemRepository
{
    public Task<List<MenuItem>> SearchAsync(Guid? categoryId, string? search, CancellationToken ct = default)
    {
        IQueryable<MenuItem> query = context.MenuItems
            .AsNoTracking()
            .Include(m => m.Category)
            .Include(m => m.Extras)
            .Where(m => !m.IsDeleted);

        if (categoryId is not null)
        {
            query = query.Where(m => m.CategoryId == categoryId);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = $"%{search.Trim()}%";
            query = query.Where(m => EF.Functions.ILike(m.Name, pattern));
        }

        return query
            .OrderBy(m => m.Category.SortOrder)
            .ThenBy(m => m.Category.Name)
            .ThenBy(m => m.Name)
            .ToListAsync(ct);
    }

    public async Task<(int Dishes, int SoldOut)> CountActiveAsync(CancellationToken ct = default)
    {
        IQueryable<MenuItem> active = context.MenuItems.Where(m => !m.IsDeleted);
        int dishes = await active.CountAsync(ct);
        int soldOut = await active.CountAsync(m => !m.IsAvailable, ct);
        return (dishes, soldOut);
    }

    public Task<MenuItem?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        context.MenuItems
            .Include(m => m.Category)
            .Include(m => m.Extras)
            .SingleOrDefaultAsync(m => m.Id == id && !m.IsDeleted, ct);

    public Task<List<MenuItem>> GetByCategoryAsync(Guid categoryId, CancellationToken ct = default) =>
        context.MenuItems
            .Include(m => m.Category)
            .Include(m => m.Extras)
            .Where(m => m.CategoryId == categoryId && !m.IsDeleted)
            .ToListAsync(ct);

    public void Add(MenuItem item) => context.MenuItems.Add(item);

    public void AddExtra(MenuItemExtra extra) => context.MenuItemExtras.Add(extra);

    public void RemoveExtra(MenuItemExtra extra) => context.MenuItemExtras.Remove(extra);

    public Task SaveChangesAsync(CancellationToken ct = default) => context.SaveChangesAsync(ct);
}
