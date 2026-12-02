using Client.Web.Models.Entities;

namespace Client.Web.Repositories;

public interface IRecommendationRepository
{
    Task<CustomerOrderHistory> GetOrderHistoryAsync(Guid customerId, int orderCount, CancellationToken ct = default);

    Task<List<MenuItem>> GetAvailableDishesAsync(CancellationToken ct = default);

    Task<List<Guid>> GetMostOrderedDishIdsAsync(int count, CancellationToken ct = default);
}

public sealed record CustomerOrderHistory(Guid? LatestOrderId, IReadOnlyList<string> DishNames)
{
    public static readonly CustomerOrderHistory Empty = new(null, []);
}
