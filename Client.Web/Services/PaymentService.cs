using Client.Web.Models.Entities;
using Client.Web.Models.Enums;
using Client.Web.Models.ViewModels;
using Client.Web.Options;
using Client.Web.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shared.Contracts.Enums;
using Shared.Contracts.Messages;
using Shared.Persistence.Outbox;

namespace Client.Web.Services;

public class PaymentService(
    IPaymentRepository payments,
    IStripeGateway stripe,
    IOutbox outbox,
    IOptions<StripeOptions> options,
    ILogger<PaymentService> logger) : IPaymentService
{
    public const string ProviderName = "Stripe";
    public const int MaxSaveAttempts = 3;
    public const string SessionCompletedEvent = "checkout.session.completed";
    public const string AsyncPaymentSucceededEvent = "checkout.session.async_payment_succeeded";
    public const string SessionExpiredEvent = "checkout.session.expired";

    private readonly StripeOptions _options = options.Value;

    public async Task<ServiceResult<string>> StartCheckoutAsync(
        Guid orderId, Guid customerId, string successUrl, string cancelUrl, CancellationToken ct = default)
    {
        Order? order = await payments.GetOrderForPaymentAsync(orderId, ct);
        if (order is null || order.CustomerId != customerId)
        {
            return ServiceResult<string>.Failure(OrderErrors.OrderNotFound);
        }

        ServiceError? blocked = CheckoutBlockerOf(order);
        if (blocked is not null)
        {
            return ServiceResult<string>.Failure(blocked);
        }

        string? openUrl = await OpenSessionUrlAsync(order, ct);
        if (openUrl is not null)
        {
            return ServiceResult<string>.Success(openUrl);
        }

        StripeCheckoutSession session;
        try
        {
            session = await stripe.CreateCheckoutSessionAsync(new StripeCheckoutRequest(
                order.Id,
                order.OrderNumber,
                order.Customer.Email,
                LinesOf(order),
                successUrl,
                cancelUrl), ct);
        }
        catch (PaymentGatewayException exception)
        {
            logger.LogError(exception, "Stripe checkout could not start for order {OrderId}", order.Id);
            return ServiceResult<string>.Failure(PaymentErrors.GatewayUnavailable);
        }

        if (order.Payment is null)
        {
            payments.Add(new Payment
            {
                Id = Guid.NewGuid(),
                OrderId = order.Id,
                Provider = ProviderName,
                ProviderSessionId = session.Id,
                Amount = order.Total,
                Method = PaymentMethod.Online,
                Status = PaymentAttemptStatus.Pending
            });
        }
        else
        {
            order.Payment.ProviderSessionId = session.Id;
            order.Payment.Amount = order.Total;
            order.Payment.Status = PaymentAttemptStatus.Pending;
        }

        await payments.SaveChangesAsync(ct);

        return session.Url is null
            ? ServiceResult<string>.Failure(PaymentErrors.GatewayUnavailable)
            : ServiceResult<string>.Success(session.Url);
    }

    public async Task CloseCheckoutAsync(Guid orderId, CancellationToken ct = default)
    {
        Order? order = await payments.GetOrderForPaymentAsync(orderId, ct);
        if (order?.Payment is not { Status: PaymentAttemptStatus.Pending, ProviderSessionId: { } sessionId } payment)
        {
            return;
        }

        try
        {
            await stripe.ExpireCheckoutSessionAsync(sessionId, ct);
        }
        catch (PaymentGatewayException exception)
        {
            logger.LogWarning(exception, "Stripe session {SessionId} of order {OrderId} could not be closed", sessionId, orderId);
            return;
        }

        payment.Status = PaymentAttemptStatus.Failed;
        await payments.SaveChangesAsync(ct);
    }

    public async Task<PaymentConfirmation> ConfirmCheckoutAsync(string sessionId, Guid customerId, CancellationToken ct = default)
    {
        StripeCheckoutSession session;
        try
        {
            session = await stripe.GetCheckoutSessionAsync(sessionId, ct);
        }
        catch (PaymentSessionNotFoundException)
        {
            logger.LogWarning("Stripe has no checkout session {SessionId}", sessionId);
            return new PaymentConfirmation(null, null, OrderErrors.OrderNotFound);
        }
        catch (PaymentGatewayException exception)
        {
            logger.LogError(exception, "Stripe session {SessionId} could not be read", sessionId);
            return new PaymentConfirmation(null, null, PaymentErrors.GatewayUnavailable);
        }

        return await ApplyAsync(session, customerId, ct);
    }

    public async Task<ServiceResult> HandleWebhookAsync(string json, string signature, CancellationToken ct = default)
    {
        StripeWebhookEvent stripeEvent;
        try
        {
            stripeEvent = stripe.ReadWebhookEvent(json, signature);
        }
        catch (InvalidWebhookException exception)
        {
            logger.LogWarning(exception, "Refused a Stripe webhook: {Reason}", exception.Message);
            return ServiceResult.Failure(PaymentErrors.InvalidWebhook);
        }

        if (stripeEvent.Session is null)
        {
            return ServiceResult.Success();
        }

        switch (stripeEvent.Type)
        {
            case SessionCompletedEvent:
            case AsyncPaymentSucceededEvent:
                PaymentConfirmation confirmation = await ApplyAsync(stripeEvent.Session, null, ct);
                if (!confirmation.Succeeded)
                {
                    logger.LogInformation("Stripe {EventType} for session {SessionId} changed nothing: {Reason}",
                        stripeEvent.Type, stripeEvent.Session.Id, confirmation.Error!.Code);
                }
                break;
            case SessionExpiredEvent:
                await MarkExpiredAsync(stripeEvent.Session, ct);
                break;
        }

        return ServiceResult.Success();
    }

    public async Task<PaymentFailedViewModel?> GetFailedAsync(Guid orderId, Guid customerId, CancellationToken ct = default)
    {
        Order? order = await payments.GetOrderForPaymentAsync(orderId, ct);
        if (order is null || order.CustomerId != customerId)
        {
            return null;
        }

        ServiceError? blocked = CheckoutBlockerOf(order);
        return new PaymentFailedViewModel
        {
            OrderId = order.Id,
            OrderNumber = order.OrderNumber,
            Total = order.Total,
            CanRetry = blocked is null,
            Message = blocked?.Message ?? PaymentErrors.NotPaid.Message
        };
    }

    public static long ToMinorUnits(decimal amount) =>
        (long)decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);

    private async Task<PaymentConfirmation> ApplyAsync(StripeCheckoutSession session, Guid? customerId, CancellationToken ct)
    {
        if (session.OrderId is not { } orderId)
        {
            logger.LogWarning("Stripe session {SessionId} has no order id", session.Id);
            return new PaymentConfirmation(null, null, OrderErrors.OrderNotFound);
        }

        for (int attempt = 1; ; attempt++)
        {
            Order? order = await payments.GetOrderForPaymentAsync(orderId, ct);
            if (order is null || (customerId is not null && order.CustomerId != customerId))
            {
                return new PaymentConfirmation(null, null, OrderErrors.OrderNotFound);
            }

            if (order.PaymentStatus == PaymentStatus.Paid)
            {
                if (session.IsPaid && order.Payment?.ProviderSessionId is { } paidSessionId && paidSessionId != session.Id)
                {
                    logger.LogError(
                        "Order {OrderId} was paid twice: Stripe session {SessionId} came after {PaidSessionId}. Refund it in Stripe.",
                        order.Id, session.Id, paidSessionId);
                }

                return new PaymentConfirmation(order.Id, ToSuccess(order), null);
            }

            if (!session.IsPaid)
            {
                return new PaymentConfirmation(order.Id, null, PaymentErrors.NotPaid);
            }

            if (session.AmountTotal != ToMinorUnits(order.Total)
                || !string.Equals(session.Currency, _options.Currency, StringComparison.OrdinalIgnoreCase))
            {
                logger.LogError(
                    "Stripe session {SessionId} charged {Amount} {Currency} but order {OrderId} totals {Total}",
                    session.Id, session.AmountTotal, session.Currency, order.Id, order.Total);
                return new PaymentConfirmation(order.Id, null, PaymentErrors.AmountMismatch);
            }

            if (order.PaymentMethod != PaymentMethod.Online)
            {
                logger.LogError("Stripe session {SessionId} paid order {OrderId}, which is a cash order", session.Id, order.Id);
                return new PaymentConfirmation(order.Id, null, PaymentErrors.NotOnline);
            }

            MarkPaid(order, session);

            try
            {
                await payments.SaveChangesAsync(ct);
                logger.LogInformation("Order {OrderId} paid with Stripe session {SessionId}", order.Id, session.Id);
                if (order.Status is OrderStatus.Cancelled or OrderStatus.Rejected)
                {
                    logger.LogError("Order {OrderId} was paid after it was {Status}. Refund it in Stripe.", order.Id, order.Status);
                }
                return new PaymentConfirmation(order.Id, ToSuccess(order), null);
            }
            catch (DbUpdateException exception) when (attempt < MaxSaveAttempts)
            {
                logger.LogInformation(exception,
                    "Order {OrderId} changed while saving its payment, reading it again (attempt {Attempt})", order.Id, attempt);
                payments.DiscardChanges();
            }
        }
    }

    private void MarkPaid(Order order, StripeCheckoutSession session)
    {
        DateTime paidAt = DateTime.UtcNow;
        Payment payment = order.Payment ?? NewPayment(order);

        payment.ProviderSessionId = session.Id;
        payment.Amount = order.Total;
        payment.Status = PaymentAttemptStatus.Succeeded;
        payment.PaidAt = paidAt;
        order.PaymentStatus = PaymentStatus.Paid;

        outbox.Add(new PaymentCompleted
        {
            CreatedAt = paidAt,
            CorrelationId = order.Id,
            OrderId = order.Id,
            PaymentId = payment.Id,
            Amount = order.Total,
            Method = PaymentMethod.Online,
            PaidAt = paidAt
        });
    }

    private Payment NewPayment(Order order)
    {
        Payment payment = new()
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            Provider = ProviderName,
            Method = PaymentMethod.Online
        };
        payments.Add(payment);
        order.Payment = payment;
        return payment;
    }

    private async Task MarkExpiredAsync(StripeCheckoutSession session, CancellationToken ct)
    {
        if (session.OrderId is not { } orderId)
        {
            return;
        }

        Order? order = await payments.GetOrderForPaymentAsync(orderId, ct);
        if (order?.Payment is { Status: PaymentAttemptStatus.Pending } payment && payment.ProviderSessionId == session.Id)
        {
            payment.Status = PaymentAttemptStatus.Failed;
            await payments.SaveChangesAsync(ct);
        }
    }

    private async Task<string?> OpenSessionUrlAsync(Order order, CancellationToken ct)
    {
        if (order.Payment is not { Status: PaymentAttemptStatus.Pending, ProviderSessionId: { } sessionId })
        {
            return null;
        }

        try
        {
            StripeCheckoutSession session = await stripe.GetCheckoutSessionAsync(sessionId, ct);
            return session.IsOpen ? session.Url : null;
        }
        catch (PaymentGatewayException exception)
        {
            logger.LogWarning(exception, "Stripe session {SessionId} could not be read, starting a new one", sessionId);
            return null;
        }
    }

    public static bool CanPayOnline(Order order) => CheckoutBlockerOf(order) is null;

    private static ServiceError? CheckoutBlockerOf(Order order) => order switch
    {
        { PaymentStatus: PaymentStatus.Paid } => PaymentErrors.AlreadyPaid,
        { PaymentMethod: not PaymentMethod.Online } => PaymentErrors.NotOnline,
        { Status: not OrderStatus.Placed } => PaymentErrors.OrderClosed,
        _ => null
    };

    private static List<StripeCheckoutLine> LinesOf(Order order) =>
        order.Items
            .OrderBy(i => i.CreatedAt)
            .ThenBy(i => i.Name)
            .Select(i => new StripeCheckoutLine(
                i.Name,
                i.Extras.Count == 0 ? null : "With " + string.Join(", ", i.Extras.OrderBy(e => e.Name).Select(e => e.Name)),
                ToMinorUnits(i.UnitPrice + i.Extras.Sum(e => e.Price)),
                i.Quantity))
            .ToList();

    private static PaymentSuccessViewModel ToSuccess(Order order) => new()
    {
        OrderId = order.Id,
        OrderNumber = order.OrderNumber,
        Amount = order.Payment?.Amount ?? order.Total,
        PaidAt = order.Payment?.PaidAt ?? DateTime.UtcNow
    };
}
