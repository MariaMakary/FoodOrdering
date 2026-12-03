using Client.Web.Models.ViewModels;

namespace Client.Web.Services;

public interface IPaymentService
{
    Task<ServiceResult<string>> StartCheckoutAsync(
        Guid orderId, Guid customerId, string successUrl, string cancelUrl, CancellationToken ct = default);

    Task CloseCheckoutAsync(Guid orderId, CancellationToken ct = default);

    Task<PaymentConfirmation> ConfirmCheckoutAsync(string sessionId, Guid customerId, CancellationToken ct = default);

    Task<ServiceResult> HandleWebhookAsync(string json, string signature, CancellationToken ct = default);

    Task<PaymentFailedViewModel?> GetFailedAsync(Guid orderId, Guid customerId, CancellationToken ct = default);
}

public record PaymentConfirmation(Guid? OrderId, PaymentSuccessViewModel? Paid, ServiceError? Error)
{
    public bool Succeeded => Error is null;
}
