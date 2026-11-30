using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Admin.Web.Hubs;

[Authorize]
public class AdminHub : Hub
{
    public const string Path = "/hubs/admin";
    public const string NewOrderEvent = "NewOrder";
    public const string OrderUpdatedEvent = "OrderUpdated";
    public const string PendingCountChangedEvent = "PendingCountChanged";
}
