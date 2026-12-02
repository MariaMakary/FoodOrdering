using Admin.Web.Models.ViewModels;
using Shared.Contracts.Enums;

namespace Admin.Web.Hubs;

public interface IAdminNotifier
{
    Task NewOrderAsync(OrderCardViewModel orderCard, CancellationToken ct = default);
    Task OrderUpdatedAsync(Guid orderId, OrderStatus status, bool isPaid, CancellationToken ct = default);
    Task PendingCountChangedAsync(int count, CancellationToken ct = default);
}
