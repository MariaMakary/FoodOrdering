namespace Client.Web.Services;

public static class PaymentErrors
{
    public static readonly ServiceError NotOnline =
        new(nameof(NotOnline), "This order is paid in cash, so there is nothing to pay online.");

    public static readonly ServiceError AlreadyPaid =
        new(nameof(AlreadyPaid), "This order is already paid.");

    public static readonly ServiceError OrderClosed =
        new(nameof(OrderClosed), "This order was cancelled or rejected, so it can't be paid.");

    public static readonly ServiceError NotPaid =
        new(nameof(NotPaid), "The payment was not completed.");

    public static readonly ServiceError AmountMismatch =
        new(nameof(AmountMismatch), "The amount Stripe charged doesn't match the order. Please contact us before paying again.");

    public static readonly ServiceError GatewayUnavailable =
        new(nameof(GatewayUnavailable), "We couldn't reach the payment service. Please try again in a moment.");

    public static readonly ServiceError InvalidWebhook =
        new(nameof(InvalidWebhook), "The webhook signature is not valid.");
}
