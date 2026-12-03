namespace Client.Web.Services;

public interface IStripeGateway
{
    Task<StripeCheckoutSession> CreateCheckoutSessionAsync(StripeCheckoutRequest request, CancellationToken ct = default);

    Task<StripeCheckoutSession> GetCheckoutSessionAsync(string sessionId, CancellationToken ct = default);

    Task ExpireCheckoutSessionAsync(string sessionId, CancellationToken ct = default);

    StripeWebhookEvent ReadWebhookEvent(string json, string signature);
}

public record StripeCheckoutRequest(
    Guid OrderId,
    string OrderNumber,
    string? CustomerEmail,
    IReadOnlyList<StripeCheckoutLine> Lines,
    string SuccessUrl,
    string CancelUrl);

public record StripeCheckoutLine(string Name, string? Description, long UnitAmount, int Quantity);

public record StripeCheckoutSession(
    string Id,
    string? Url,
    bool IsPaid,
    long? AmountTotal,
    string? Currency,
    Guid? OrderId)
{
    public bool IsOpen { get; init; }
}

public record StripeWebhookEvent(string Type, StripeCheckoutSession? Session);

public class PaymentGatewayException(string message, Exception innerException) : Exception(message, innerException);

public class PaymentSessionNotFoundException(string sessionId, Exception innerException)
    : PaymentGatewayException($"Stripe has no checkout session {sessionId}.", innerException);

public class InvalidWebhookException(string message, Exception? innerException = null) : Exception(message, innerException);
