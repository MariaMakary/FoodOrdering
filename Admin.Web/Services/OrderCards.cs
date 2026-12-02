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

    public static string NextActionLabelOf(OrderStatus next) => next switch
    {
        OrderStatus.Preparing => "Start cooking",
        OrderStatus.Ready => "Mark ready",
        OrderStatus.OutForDelivery => "Send out",
        OrderStatus.Delivered => "Delivered",
        _ => $"Move to {TitleOf(next)}"
    };

    public static string PayStateOf(bool isPaid, PaymentMethod paymentMethod) => isPaid
        ? "Paid"
        : paymentMethod == PaymentMethod.Cash ? "Cash" : "Awaiting";
}
