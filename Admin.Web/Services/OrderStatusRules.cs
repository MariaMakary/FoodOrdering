using Shared.Contracts.Enums;

namespace Admin.Web.Services;

public static class OrderStatusRules
{
    private static readonly HashSet<(OrderStatus From, OrderStatus To)> StaffChanges =
    [
        (OrderStatus.Placed, OrderStatus.Accepted),
        (OrderStatus.Placed, OrderStatus.Rejected),
        (OrderStatus.Accepted, OrderStatus.Preparing),
        (OrderStatus.Preparing, OrderStatus.Ready),
        (OrderStatus.Ready, OrderStatus.OutForDelivery),
        (OrderStatus.Ready, OrderStatus.Delivered),
        (OrderStatus.OutForDelivery, OrderStatus.Delivered)
    ];

    public static bool IsFinal(OrderStatus status) =>
        status is OrderStatus.Delivered or OrderStatus.Rejected or OrderStatus.Cancelled;

    public static bool CanChange(OrderStatus current, OrderStatus next, DeliveryType deliveryType)
    {
        if (next == OrderStatus.OutForDelivery && deliveryType == DeliveryType.Pickup)
        {
            return false;
        }

        return StaffChanges.Contains((current, next));
    }

    public static bool IsAwaitingOnlinePayment(PaymentMethod paymentMethod, PaymentStatus paymentStatus) =>
        paymentMethod == PaymentMethod.Online && paymentStatus == PaymentStatus.Unpaid;

    public static OrderStatus? GetNextStatus(OrderStatus current, DeliveryType deliveryType) => current switch
    {
        OrderStatus.Accepted => OrderStatus.Preparing,
        OrderStatus.Preparing => OrderStatus.Ready,
        OrderStatus.Ready => deliveryType == DeliveryType.Pickup ? OrderStatus.Delivered : OrderStatus.OutForDelivery,
        OrderStatus.OutForDelivery => OrderStatus.Delivered,
        _ => null
    };
}
