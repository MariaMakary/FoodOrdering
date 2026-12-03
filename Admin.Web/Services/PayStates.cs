using Shared.Contracts.Enums;

namespace Admin.Web.Services;

public static class PayStates
{
    public const string Paid = "Paid";
    public const string Cash = "Cash";
    public const string Awaiting = "Awaiting";
    public const string Refund = "Refund";

    public static string Of(bool isPaid, PaymentMethod paymentMethod, OrderStatus status) => isPaid
        ? status is OrderStatus.Cancelled or OrderStatus.Rejected ? Refund : Paid
        : paymentMethod == PaymentMethod.Cash ? Cash : Awaiting;

    public static string LabelOf(string payState) => payState switch
    {
        Awaiting => "Awaiting payment",
        Refund => "Needs refund",
        _ => payState
    };
}
