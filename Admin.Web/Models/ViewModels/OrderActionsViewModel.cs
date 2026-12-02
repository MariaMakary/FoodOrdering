using Shared.Contracts.Enums;

namespace Admin.Web.Models.ViewModels;

public class OrderActionsViewModel
{
    public Guid Id { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public OrderStatus Status { get; init; }
    public DeliveryType DeliveryType { get; init; }
    public bool IsAwaitingPayment { get; init; }
    public string ReturnUrl { get; init; } = string.Empty;
    public bool CanAcceptOrReject { get; init; }
    public string? NextActionLabel { get; init; }
    public bool IsFinal { get; init; }
}
