using Admin.Web.Models.Entities;

namespace Admin.Web.Repositories;

public interface IRatingRepository
{
    Task<bool> OrderExistsAsync(Guid orderId, CancellationToken ct = default);

    Task<bool> ExistsAsync(Guid ratingId, CancellationToken ct = default);

    Task<bool> ExistsForDishAsync(Guid orderId, Guid menuItemId, CancellationToken ct = default);

    Task<int> CountAsync(Guid? dishId, int? stars, CancellationToken ct = default);
    Task<List<Rating>> GetPageAsync(Guid? dishId, int? stars, int skip, int take, CancellationToken ct = default);
    Task<List<MenuItem>> GetRatedDishesAsync(CancellationToken ct = default);
    Task<MenuItem?> GetDishAsync(Guid dishId, CancellationToken ct = default);
    Task<Dictionary<int, int>> CountByStarsAsync(Guid dishId, CancellationToken ct = default);
    Task<List<Rating>> GetLatestCommentsAsync(Guid dishId, int count, CancellationToken ct = default);
    void Add(Rating rating);

    Task SaveChangesAsync(CancellationToken ct = default);
}
