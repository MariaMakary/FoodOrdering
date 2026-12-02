using Shared.Contracts.Enums;

namespace Client.Web.Services;

public static class PaymentStatusTexts
{
    public const string PaidClass = "pay-badge--paid";
    public const string CashClass = "pay-badge--cash";
    public const string WaitingClass = "pay-badge--waiting";
    public const string ClosedClass = "pay-badge--closed";

    public static string LabelOf(PaymentStatus status, DeliveryType deliveryType, OrderStatus orderStatus) => status switch
    {
        PaymentStatus.Paid => "Paid",
        PaymentStatus.Unpaid when IsClosed(orderStatus) => "Not paid",
        PaymentStatus.CashOnDelivery when IsClosed(orderStatus) => "Not charged",
        PaymentStatus.CashOnDelivery => deliveryType == DeliveryType.Pickup ? "Pay at the counter" : "Cash on delivery",
        PaymentStatus.Unpaid => "Waiting for payment",
        _ => status.ToString()
    };

    public static string BadgeClassOf(PaymentStatus status, OrderStatus orderStatus) => status switch
    {
        PaymentStatus.Paid => PaidClass,
        _ when IsClosed(orderStatus) => ClosedClass,
        PaymentStatus.CashOnDelivery => CashClass,
        _ => WaitingClass
    };

    private static bool IsClosed(OrderStatus orderStatus) => orderStatus is OrderStatus.Cancelled or OrderStatus.Rejected;
}
