using Admin.Web.Models.Entities;

namespace Admin.Web.Repositories;

public interface IMenuItemRepository
{
    Task<List<MenuItem>> SearchAsync(Guid? categoryId, string? search, CancellationToken ct = default);
    Task<(int Dishes, int SoldOut)> CountActiveAsync(CancellationToken ct = default);
    Task<MenuItem?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<MenuItem>> GetByCategoryAsync(Guid categoryId, CancellationToken ct = default);
    void Add(MenuItem item);
    void AddExtra(MenuItemExtra extra);
    void RemoveExtra(MenuItemExtra extra);
    Task SaveChangesAsync(CancellationToken ct = default);
}
