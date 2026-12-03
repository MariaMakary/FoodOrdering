using Client.Web.Options;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace Client.Web.Services;

public class StripeGateway(IStripeClient stripe, IOptions<StripeOptions> options) : IStripeGateway
{
    public const string OrderIdKey = "order_id";
    public const string OrderNumberKey = "order_number";
    public const string PaidStatus = "paid";
    public const string OpenStatus = "open";
    public const string ResourceMissingCode = "resource_missing";

    private readonly StripeOptions _options = options.Value;

    public async Task<StripeCheckoutSession> CreateCheckoutSessionAsync(StripeCheckoutRequest request, CancellationToken ct = default)
    {
        Dictionary<string, string> metadata = new()
        {
            [OrderIdKey] = request.OrderId.ToString(),
            [OrderNumberKey] = request.OrderNumber
        };

        SessionCreateOptions sessionOptions = new()
        {
            Mode = "payment",
            ClientReferenceId = request.OrderId.ToString(),
            CustomerEmail = request.CustomerEmail,
            SuccessUrl = request.SuccessUrl,
            CancelUrl = request.CancelUrl,
            Metadata = metadata,
            PaymentIntentData = new SessionPaymentIntentDataOptions
            {
                Description = $"{_options.ProductPrefix} {request.OrderNumber}",
                Metadata = metadata
            },
            LineItems = request.Lines.Select(line => new SessionLineItemOptions
            {
                Quantity = line.Quantity,
                PriceData = new SessionLineItemPriceDataOptions
                {
                    Currency = _options.Currency,
                    UnitAmount = line.UnitAmount,
                    ProductData = new SessionLineItemPriceDataProductDataOptions
                    {
                        Name = line.Name,
                        Description = string.IsNullOrWhiteSpace(line.Description) ? null : line.Description
                    }
                }
            }).ToList()
        };

        try
        {
            Session session = await new SessionService(stripe).CreateAsync(sessionOptions, cancellationToken: ct);
            return ToCheckoutSession(session);
        }
        catch (StripeException exception)
        {
            throw new PaymentGatewayException("Stripe could not create the checkout session.", exception);
        }
    }

    public async Task<StripeCheckoutSession> GetCheckoutSessionAsync(string sessionId, CancellationToken ct = default)
    {
        try
        {
            Session session = await new SessionService(stripe).GetAsync(sessionId, cancellationToken: ct);
            return ToCheckoutSession(session);
        }
        catch (StripeException exception) when (exception.StripeError?.Code == ResourceMissingCode)
        {
            throw new PaymentSessionNotFoundException(sessionId, exception);
        }
        catch (StripeException exception)
        {
            throw new PaymentGatewayException("Stripe could not return the checkout session.", exception);
        }
    }

    public async Task ExpireCheckoutSessionAsync(string sessionId, CancellationToken ct = default)
    {
        try
        {
            await new SessionService(stripe).ExpireAsync(sessionId, cancellationToken: ct);
        }
        catch (StripeException exception)
        {
            throw new PaymentGatewayException("Stripe could not expire the checkout session.", exception);
        }
    }

    public StripeWebhookEvent ReadWebhookEvent(string json, string signature)
    {
        if (string.IsNullOrWhiteSpace(_options.WebhookSecret))
        {
            throw new InvalidWebhookException(
                $"{StripeOptions.SectionName}:{nameof(StripeOptions.WebhookSecret)} is missing. Set it from `stripe listen`.");
        }

        Event stripeEvent;
        try
        {
            stripeEvent = EventUtility.ConstructEvent(json, signature, _options.WebhookSecret, throwOnApiVersionMismatch: false);
        }
        catch (StripeException exception)
        {
            throw new InvalidWebhookException("The Stripe signature is not valid.", exception);
        }

        return new StripeWebhookEvent(
            stripeEvent.Type,
            stripeEvent.Data.Object is Session session ? ToCheckoutSession(session) : null);
    }

    private static StripeCheckoutSession ToCheckoutSession(Session session) =>
        new(
            session.Id,
            session.Url,
            session.PaymentStatus == PaidStatus,
            session.AmountTotal,
            session.Currency,
            session.Metadata is not null
                && session.Metadata.TryGetValue(OrderIdKey, out string? orderId)
                && Guid.TryParse(orderId, out Guid parsed)
                ? parsed
                : null)
        {
            IsOpen = session.Status == OpenStatus
        };
}
