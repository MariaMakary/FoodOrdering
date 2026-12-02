using Admin.Web.Models.Entities;

namespace Admin.Web.Repositories;

public interface ICategoryRepository
{
    Task<List<Category>> GetAllAsync(CancellationToken ct = default);
    Task<Dictionary<Guid, int>> CountActiveDishesAsync(CancellationToken ct = default);
    Task<Category?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken ct = default);
    Task<int> CountDishesAsync(Guid categoryId, bool includeDeleted, CancellationToken ct = default);
    void Add(Category category);
    void Remove(Category category);
    Task<bool> TrySaveChangesAsync(CancellationToken ct = default);
}
