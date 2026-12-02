using Admin.Web.Models.Entities;
using Shared.Contracts.Enums;

namespace Admin.Web.Repositories;

public interface IOrderRepository
{
    Task<bool> ExistsAsync(Guid orderId, CancellationToken ct = default);

    Task<Order?> GetOrderAsync(Guid orderId, CancellationToken ct = default);

    Task<OrderStatusHistory?> GetLatestStatusChangeAsync(Guid orderId, OrderStatus status, CancellationToken ct = default);

    Task<List<Order>> GetActiveAsync(IReadOnlyCollection<OrderStatus> activeStatuses, CancellationToken ct = default);
    Task<int> CountPendingAsync(CancellationToken ct = default);
    Task<int> CountHistoryAsync(OrderHistoryFilter filter, CancellationToken ct = default);
    Task<List<Order>> GetHistoryPageAsync(OrderHistoryFilter filter, int skip, int take, CancellationToken ct = default);
    Task<Order?> GetDetailsAsync(Guid orderId, CancellationToken ct = default);
    void Add(Order order);

    void AddHistory(OrderStatusHistory history);

    Task SaveChangesAsync(CancellationToken ct = default);
    Task<bool> TrySaveChangesAsync(CancellationToken ct = default);
}
