using Client.Web.Data;
using Client.Web.Models.Entities;
using Client.Web.Models.Enums;
using Client.Web.Options;
using Client.Web.Repositories;
using Client.Web.Services;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shared.Contracts.Enums;
using Shared.Contracts.Messages;
using Shared.Persistence.Outbox;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Client;

[Collection(PostgresCollection.Name)]
public class PaymentServiceTests(PostgresFixture postgres)
{
    private const string FirstSessionId = "cs_test_first";
    private const string SecondSessionId = "cs_test_second";

    private readonly ClientMenuSeed _seed = new();
    private readonly IStripeGateway _stripe = Substitute.For<IStripeGateway>();

    [Fact]
    public async Task StartCheckoutAsync_ShouldKeepOnePaymentRowPerOrder_WhenTheCustomerTriesAgainAfterTheFirstSessionClosed()
    {
        (string connectionString, Guid orderId) = await SeedOnlineOrderAsync();
        _stripe.CreateCheckoutSessionAsync(Arg.Any<StripeCheckoutRequest>(), Arg.Any<CancellationToken>())
            .Returns(Session(orderId, FirstSessionId, isPaid: false), Session(orderId, SecondSessionId, isPaid: false));
        _stripe.GetCheckoutSessionAsync(FirstSessionId, Arg.Any<CancellationToken>())
            .Returns(Session(orderId, FirstSessionId, isPaid: false) with { IsOpen = false });

        await using (ClientDbContext first = postgres.NewDbContext<ClientDbContext>(connectionString))
        {
            (await NewService(first).StartCheckoutAsync(orderId, _seed.Sara.Id, "https://s", "https://c")).Succeeded.ShouldBeTrue();
        }

        await using (ClientDbContext second = postgres.NewDbContext<ClientDbContext>(connectionString))
        {
            (await NewService(second).StartCheckoutAsync(orderId, _seed.Sara.Id, "https://s", "https://c")).Succeeded.ShouldBeTrue();
        }

        await using ClientDbContext check = postgres.NewDbContext<ClientDbContext>(connectionString);
        Payment payment = await check.Payments.SingleAsync();
        payment.OrderId.ShouldBe(orderId);
        payment.ProviderSessionId.ShouldBe(SecondSessionId);
        payment.Status.ShouldBe(PaymentAttemptStatus.Pending);
        payment.Amount.ShouldBe(24.00m);
        (await check.Orders.SingleAsync()).PaymentStatus.ShouldBe(PaymentStatus.Unpaid);
    }

    [Fact]
    public async Task ConfirmCheckoutAsync_ShouldSaveThePaymentAndOnePaymentCompleted_WhenTheSuccessPageIsRefreshed()
    {
        (string connectionString, Guid orderId) = await SeedOnlineOrderAsync();
        _stripe.GetCheckoutSessionAsync(FirstSessionId, Arg.Any<CancellationToken>())
            .Returns(Session(orderId, FirstSessionId, isPaid: true));

        for (int visit = 0; visit < 2; visit++)
        {
            await using ClientDbContext context = postgres.NewDbContext<ClientDbContext>(connectionString);
            PaymentConfirmation confirmation = await NewService(context).ConfirmCheckoutAsync(FirstSessionId, _seed.Sara.Id);
            confirmation.Succeeded.ShouldBeTrue();
        }

        await AssertPaidOnceAsync(connectionString, orderId);
    }

    [Fact]
    public async Task ConfirmCheckoutAsync_ShouldSendPaymentCompletedOnce_WhenTheWebhookAndTheSuccessPageArriveTogether()
    {
        (string connectionString, Guid orderId) = await SeedOnlineOrderAsync();
        StripeCheckoutSession paid = Session(orderId, FirstSessionId, isPaid: true);
        _stripe.GetCheckoutSessionAsync(FirstSessionId, Arg.Any<CancellationToken>()).Returns(paid);
        _stripe.ReadWebhookEvent("{}", "sig").Returns(new StripeWebhookEvent(PaymentService.SessionCompletedEvent, paid));

        BeforeFirstSave webhookFirst = new(async () =>
        {
            await using ClientDbContext webhookContext = postgres.NewDbContext<ClientDbContext>(connectionString);
            (await NewService(webhookContext).HandleWebhookAsync("{}", "sig")).Succeeded.ShouldBeTrue();
        });

        await using (ClientDbContext pageContext = NewContext(connectionString, webhookFirst))
        {
            PaymentConfirmation confirmation = await NewService(pageContext).ConfirmCheckoutAsync(FirstSessionId, _seed.Sara.Id);
            confirmation.Succeeded.ShouldBeTrue();
            confirmation.Paid!.Amount.ShouldBe(24.00m);
        }

        webhookFirst.Ran.ShouldBeTrue();
        await AssertPaidOnceAsync(connectionString, orderId);
    }

    [Fact]
    public async Task ConfirmCheckoutAsync_ShouldChangeNothing_WhenStripeSaysTheSessionIsNotPaid()
    {
        (string connectionString, Guid orderId) = await SeedOnlineOrderAsync();
        _stripe.GetCheckoutSessionAsync(FirstSessionId, Arg.Any<CancellationToken>())
            .Returns(Session(orderId, FirstSessionId, isPaid: false));

        await using (ClientDbContext context = postgres.NewDbContext<ClientDbContext>(connectionString))
        {
            PaymentConfirmation confirmation = await NewService(context).ConfirmCheckoutAsync(FirstSessionId, _seed.Sara.Id);
            confirmation.Error.ShouldBe(PaymentErrors.NotPaid);
        }

        await using ClientDbContext check = postgres.NewDbContext<ClientDbContext>(connectionString);
        (await check.Orders.SingleAsync()).PaymentStatus.ShouldBe(PaymentStatus.Unpaid);
        (await check.Payments.CountAsync()).ShouldBe(0);
        (await check.Set<OutboxMessage>().CountAsync()).ShouldBe(0);
    }

    private async Task AssertPaidOnceAsync(string connectionString, Guid orderId)
    {
        await using ClientDbContext check = postgres.NewDbContext<ClientDbContext>(connectionString);
        (await check.Orders.SingleAsync()).PaymentStatus.ShouldBe(PaymentStatus.Paid);

        Payment payment = await check.Payments.SingleAsync();
        payment.OrderId.ShouldBe(orderId);
        payment.Status.ShouldBe(PaymentAttemptStatus.Succeeded);
        payment.ProviderSessionId.ShouldBe(FirstSessionId);
        payment.PaidAt.ShouldNotBeNull();

        OutboxMessage row = await check.Set<OutboxMessage>().SingleAsync();
        row.Type.ShouldBe(nameof(PaymentCompleted));
        PaymentCompleted message = row.ToMessage().ShouldBeOfType<PaymentCompleted>();
        message.OrderId.ShouldBe(orderId);
        message.PaymentId.ShouldBe(payment.Id);
        message.Amount.ShouldBe(24.00m);
        message.Method.ShouldBe(PaymentMethod.Online);
    }

    private async Task<(string ConnectionString, Guid OrderId)> SeedOnlineOrderAsync()
    {
        string connectionString = postgres.NewDatabaseConnectionString();
        await using ClientDbContext context = postgres.NewDbContext<ClientDbContext>(connectionString);
        await context.Database.EnsureCreatedAsync();
        await _seed.SaveAsync(context);

        DateTime placedAt = DateTime.UtcNow;
        Guid orderId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        context.Orders.Add(new Order
        {
            Id = orderId,
            OrderNumber = "FO-1000",
            CustomerId = _seed.Sara.Id,
            DeliveryType = DeliveryType.Delivery,
            Address = "Hamra Street 12, Beirut",
            PaymentMethod = PaymentMethod.Online,
            PaymentStatus = PaymentStatus.Unpaid,
            Status = OrderStatus.Placed,
            Total = 24.00m,
            LastStatusChangedAt = placedAt,
            Items =
            [
                new OrderItem
                {
                    Id = itemId,
                    OrderId = orderId,
                    MenuItemId = _seed.ChickenBurger.Id,
                    Name = "Chicken Burger",
                    UnitPrice = 9.50m,
                    Quantity = 2,
                    Extras =
                    [
                        new OrderItemExtra { Id = Guid.NewGuid(), OrderItemId = itemId, Name = "Extra cheese", Price = 1.00m },
                        new OrderItemExtra { Id = Guid.NewGuid(), OrderItemId = itemId, Name = "Bacon", Price = 1.50m }
                    ]
                }
            ],
            StatusHistory =
            [
                new OrderStatusHistory { Id = Guid.NewGuid(), OrderId = orderId, Status = OrderStatus.Placed, ChangedAt = placedAt }
            ]
        });
        await context.SaveChangesAsync();
        return (connectionString, orderId);
    }

    private PaymentService NewService(ClientDbContext context) =>
        new(
            new PaymentRepository(context),
            _stripe,
            new EfOutbox<ClientDbContext>(context),
            Microsoft.Extensions.Options.Options.Create(new StripeOptions { SecretKey = "sk_test_x", Currency = "usd" }),
            NullLogger<PaymentService>.Instance);

    private static StripeCheckoutSession Session(Guid orderId, string sessionId, bool isPaid) =>
        new(sessionId, "https://checkout.stripe.com/c/pay/" + sessionId, isPaid, 2400, "usd", orderId);

    private static ClientDbContext NewContext(string connectionString, IInterceptor interceptor)
    {
        DbContextOptions<ClientDbContext> options = new DbContextOptionsBuilder<ClientDbContext>()
            .UseNpgsql(connectionString)
            .AddInterceptors(interceptor)
            .Options;
        return new ClientDbContext(options);
    }

    private sealed class BeforeFirstSave(Func<Task> action) : SaveChangesInterceptor
    {
        public bool Ran { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (!Ran)
            {
                Ran = true;
                await action();
            }

            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
