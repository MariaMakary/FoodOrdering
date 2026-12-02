using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Client.Web;
using Client.Web.Options;
using Client.Web.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Stripe;

namespace FoodOrdering.UnitTests.Client.Services;

public class StripeGatewayTests
{
    private const string WebhookSecret = "whsec_test_secret";

    [Fact]
    public void ReadWebhookEvent_ShouldReturnThePaidSession_WhenStripeSignedTheEvent()
    {
        Guid orderId = Guid.NewGuid();
        string json = CompletedEventJson(orderId);

        StripeWebhookEvent stripeEvent = NewGateway(WebhookSecret).ReadWebhookEvent(json, Sign(json, WebhookSecret));

        stripeEvent.Type.ShouldBe(PaymentService.SessionCompletedEvent);
        stripeEvent.Session.ShouldNotBeNull();
        stripeEvent.Session.Id.ShouldBe("cs_test_abc");
        stripeEvent.Session.IsPaid.ShouldBeTrue();
        stripeEvent.Session.AmountTotal.ShouldBe(2400);
        stripeEvent.Session.Currency.ShouldBe("usd");
        stripeEvent.Session.OrderId.ShouldBe(orderId);
    }

    [Fact]
    public void ReadWebhookEvent_ShouldRefuseTheEvent_WhenItWasSignedWithAnotherSecret()
    {
        string json = CompletedEventJson(Guid.NewGuid());

        Should.Throw<InvalidWebhookException>(() =>
            NewGateway(WebhookSecret).ReadWebhookEvent(json, Sign(json, "whsec_someone_else")));
    }

    [Fact]
    public void ReadWebhookEvent_ShouldRefuseTheEvent_WhenTheBodyWasChangedAfterSigning()
    {
        string json = CompletedEventJson(Guid.NewGuid());
        string signature = Sign(json, WebhookSecret);

        Should.Throw<InvalidWebhookException>(() =>
            NewGateway(WebhookSecret).ReadWebhookEvent(json.Replace("2400", "1"), signature));
    }

    [Fact]
    public void ReadWebhookEvent_ShouldRefuseTheEvent_WhenNoWebhookSecretIsSet()
    {
        string json = CompletedEventJson(Guid.NewGuid());

        Should.Throw<InvalidWebhookException>(() => NewGateway(string.Empty).ReadWebhookEvent(json, Sign(json, WebhookSecret)));
    }

    [Theory]
    [InlineData("", "Stripe:SecretKey is missing")]
    [InlineData("sk_live_123", "must be a test key")]
    [InlineData("pk_test_123", "must be a test key")]
    public void AddClientPayments_ShouldRefuseToStart_WhenTheSecretKeyIsMissingOrNotATestKey(string secretKey, string message)
    {
        using ServiceProvider services = PaymentServices(secretKey);

        OptionsValidationException error = Should.Throw<OptionsValidationException>(
            () => services.GetRequiredService<IOptions<StripeOptions>>().Value);

        error.Message.ShouldContain(message);
    }

    [Fact]
    public void AddClientPayments_ShouldAcceptATestKey()
    {
        using ServiceProvider services = PaymentServices("sk_test_123");

        services.GetRequiredService<IOptions<StripeOptions>>().Value.SecretKey.ShouldBe("sk_test_123");
        services.GetRequiredService<IStripeClient>().ShouldNotBeNull();
    }

    private static ServiceProvider PaymentServices(string secretKey)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Stripe:SecretKey"] = secretKey,
                ["Stripe:Currency"] = "usd"
            })
            .Build();

        return new ServiceCollection().AddLogging().AddClientPayments(configuration).BuildServiceProvider();
    }

    private static StripeGateway NewGateway(string webhookSecret) =>
        new(Substitute.For<IStripeClient>(), Microsoft.Extensions.Options.Options.Create(new StripeOptions
        {
            SecretKey = "sk_test_x",
            WebhookSecret = webhookSecret
        }));

    private static string CompletedEventJson(Guid orderId) =>
        $$"""
        {
          "id": "evt_test_1",
          "object": "event",
          "api_version": "2020-08-27",
          "created": 1767225600,
          "type": "checkout.session.completed",
          "data": {
            "object": {
              "id": "cs_test_abc",
              "object": "checkout.session",
              "payment_status": "paid",
              "amount_total": 2400,
              "currency": "usd",
              "metadata": { "order_id": "{{orderId}}" }
            }
          }
        }
        """;

    private static string Sign(string json, string secret)
    {
        string timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        byte[] hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{json}"));
        return $"t={timestamp},v1={Convert.ToHexStringLower(hash)}";
    }
}
