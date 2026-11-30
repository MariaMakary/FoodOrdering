using Admin.Web.Data;
using Admin.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Admin.Web.Repositories;

public class CategoryRepository(AdminDbContext context) : ICategoryRepository
{
    public const string UniqueNameIndex = "IX_Categories_Name";

    public Task<List<Category>> GetAllAsync(CancellationToken ct = default) =>
        context.Categories
            .AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(ct);

    public Task<Dictionary<Guid, int>> CountActiveDishesAsync(CancellationToken ct = default) =>
        context.MenuItems
            .Where(m => !m.IsDeleted)
            .GroupBy(m => m.CategoryId)
            .Select(g => new { CategoryId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Count, ct);

    public Task<Category?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        context.Categories.SingleOrDefaultAsync(c => c.Id == id, ct);

    public Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken ct = default)
    {
        string lowered = name.ToLower();
        return context.Categories.AnyAsync(c => c.Name.ToLower() == lowered && c.Id != exceptId, ct);
    }

    public Task<int> CountDishesAsync(Guid categoryId, bool includeDeleted, CancellationToken ct = default) =>
        context.MenuItems.CountAsync(m => m.CategoryId == categoryId && (includeDeleted || !m.IsDeleted), ct);

    public void Add(Category category) => context.Categories.Add(category);

    public void Remove(Category category) => context.Categories.Remove(category);

    public async Task<bool> TrySaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await context.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: UniqueNameIndex
        })
        {
            context.ChangeTracker.Clear();
            return false;
        }
    }
}
