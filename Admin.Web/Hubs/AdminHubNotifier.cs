using Admin.Web.Models.ViewModels;
using Microsoft.AspNetCore.SignalR;
using Shared.Contracts.Enums;

namespace Admin.Web.Hubs;

public class AdminHubNotifier(IHubContext<AdminHub> hub) : IAdminNotifier
{
    public Task NewOrderAsync(OrderCardViewModel orderCard, CancellationToken ct = default) =>
        hub.Clients.All.SendAsync(AdminHub.NewOrderEvent, orderCard, ct);

    public Task OrderUpdatedAsync(Guid orderId, OrderStatus status, bool isPaid, CancellationToken ct = default) =>
        hub.Clients.All.SendAsync(AdminHub.OrderUpdatedEvent, orderId, status, isPaid, ct);

    public Task PendingCountChangedAsync(int count, CancellationToken ct = default) =>
        hub.Clients.All.SendAsync(AdminHub.PendingCountChangedEvent, count, ct);
}
