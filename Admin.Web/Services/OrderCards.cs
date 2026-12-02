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

    public static OrderCardViewModel From(Order order) => new()
    {
        Id = order.Id,
        OrderNumber = order.OrderNumber,
        PlacedAt = order.PlacedAt,
        CustomerName = order.CustomerName,
        ItemsSummary = string.Join(", ", order.Items.Select(i => $"{i.Quantity}× {i.Name}")),
        Total = order.Total,
        IsPaid = order.PaymentStatus == PaymentStatus.Paid,
        DeliveryType = order.DeliveryType,
        Status = order.Status
    };

    public static string TitleOf(OrderStatus status) => status switch
    {
        OrderStatus.OutForDelivery => "Out for delivery",
        _ => status.ToString()
    };
}
