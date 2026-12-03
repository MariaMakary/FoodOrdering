using Admin.Web.Models.Entities;
using Admin.Web.Models.ViewModels;
using Shared.Contracts.Enums;

namespace Admin.Web.Services;

public static class OrderCards
{
    public static readonly IReadOnlyList<OrderStatus> ActiveStatuses =
    [
        OrderStatus.Placed,
        OrderStatus.Accepted,
        OrderStatus.Preparing,
        OrderStatus.Ready,
        OrderStatus.OutForDelivery
    ];

    public const int DefaultEstimatedMinutes = 30;

    public static readonly IReadOnlyList<int> QuickEstimatedMinutes = [15, DefaultEstimatedMinutes, 45];

    public static OrderCardViewModel From(Order order) => new()
    {
        Id = order.Id,
        OrderNumber = order.OrderNumber,
        PlacedAt = order.PlacedAt,
        CustomerName = order.CustomerName,
        ItemsSummary = string.Join(", ", order.Items.Select(i => $"{i.Quantity}× {i.Name}")),
        Items = order.Items
            .Select(i => new OrderCardItemViewModel
            {
                Quantity = i.Quantity,
                Name = i.Name,
                Extras = string.Join(", ", i.Extras.Select(e => e.Name))
            })
            .ToList(),
        Total = order.Total,
        IsPaid = order.PaymentStatus == PaymentStatus.Paid,
        PaymentMethod = order.PaymentMethod,
        IsAwaitingPayment = OrderStatusRules.IsAwaitingOnlinePayment(order.PaymentMethod, order.PaymentStatus),
        DeliveryType = order.DeliveryType,
        Status = order.Status
    };

    public static string TitleOf(OrderStatus status) => status switch
    {
        OrderStatus.OutForDelivery => "Out for delivery",
        _ => status.ToString()
    };

    public static string BoardTitleOf(OrderStatus status) => status switch
    {
        OrderStatus.Placed => "New",
        OrderStatus.Preparing => "Cooking",
        _ => TitleOf(status)
    };

    public static string EmptyTextOf(OrderStatus status) => status switch
    {
        OrderStatus.Placed => "No new orders. Nice and calm.",
        OrderStatus.Accepted => "Nothing accepted yet.",
        OrderStatus.Preparing => "Nothing on the grill.",
        OrderStatus.Ready => "Nothing waiting at the pass.",
        OrderStatus.OutForDelivery => "No drivers out.",
        _ => string.Empty
    };

    public static int LateAfterMinutesOf(OrderStatus status) => status switch
    {
        OrderStatus.Placed => 5,
        OrderStatus.Accepted => 10,
        OrderStatus.Preparing => 25,
        OrderStatus.Ready => 30,
        OrderStatus.OutForDelivery => 45,
        _ => int.MaxValue
    };

    public static int MinutesWaiting(DateTime placedAtUtc, DateTimeOffset now) =>
        Math.Max(0, (int)(now.UtcDateTime - DateTime.SpecifyKind(placedAtUtc, DateTimeKind.Utc)).TotalMinutes);

    public static bool IsLate(OrderStatus status, int minutesWaiting) =>
        minutesWaiting >= LateAfterMinutesOf(status);

    public static string? NextActionLabelOf(OrderStatus current, DeliveryType deliveryType) =>
        OrderStatusRules.GetNextStatus(current, deliveryType) switch
        {
            OrderStatus.Preparing => "Start cooking",
            OrderStatus.Ready => "Mark ready",
            OrderStatus.OutForDelivery => "Send out",
            OrderStatus.Delivered when current == OrderStatus.OutForDelivery => "Mark delivered",
            OrderStatus.Delivered => "Picked up",
            _ => null
        };

    public static OrderActionsViewModel ActionsOf(OrderCardViewModel card, string returnUrl) =>
        ActionsOf(card.Id, card.OrderNumber, card.Status, card.DeliveryType, card.IsAwaitingPayment, returnUrl);

    public static OrderActionsViewModel ActionsOf(AdminOrderDetailsViewModel details, string returnUrl) =>
        ActionsOf(
            details.Id,
            details.OrderNumber,
            details.Status,
            details.DeliveryType,
            OrderStatusRules.IsAwaitingOnlinePayment(details.PaymentMethod, details.PaymentStatus),
            returnUrl);

    private static OrderActionsViewModel ActionsOf(
        Guid id,
        string orderNumber,
        OrderStatus status,
        DeliveryType deliveryType,
        bool isAwaitingPayment,
        string returnUrl) => new()
    {
        Id = id,
        OrderNumber = orderNumber,
        Status = status,
        DeliveryType = deliveryType,
        IsAwaitingPayment = isAwaitingPayment,
        ReturnUrl = returnUrl,
        CanAcceptOrReject = OrderStatusRules.CanChange(status, OrderStatus.Accepted, deliveryType),
        NextActionLabel = NextActionLabelOf(status, deliveryType),
        IsFinal = OrderStatusRules.IsFinal(status)
    };
}
