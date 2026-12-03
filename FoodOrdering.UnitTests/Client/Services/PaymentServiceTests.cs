using Client.Web.Models.Entities;
using Client.Web.Models.Enums;
using Client.Web.Models.Identity;
using Client.Web.Models.ViewModels;
using Client.Web.Options;
using Client.Web.Repositories;
using Client.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shared.Contracts.Enums;
using Shared.Contracts.Messages;
using Shared.Persistence.Outbox;
using Shouldly;

namespace FoodOrdering.UnitTests.Client.Services;

public class PaymentServiceTests
{
    private const string SuccessUrl = "https://localhost/Payment/Success?session_id={CHECKOUT_SESSION_ID}";
    private const string CancelUrl = "https://localhost/Payment/Cancel?orderId=1";
    private const string SessionId = "cs_test_123";
    private const string StripeUrl = "https://checkout.stripe.com/c/pay/cs_test_123";

    private readonly IPaymentRepository _payments = Substitute.For<IPaymentRepository>();
    private readonly IStripeGateway _stripe = Substitute.For<IStripeGateway>();
    private readonly IOutbox _outbox = Substitute.For<IOutbox>();
    private readonly Guid _customerId = Guid.NewGuid();
    private readonly PaymentService _service;

    public PaymentServiceTests()
    {
        _service = new PaymentService(
            _payments,
            _stripe,
            _outbox,
            Microsoft.Extensions.Options.Options.Create(new StripeOptions { SecretKey = "sk_test_x", Currency = "usd" }),
            NullLogger<PaymentService>.Instance);
    }

    [Fact]
    public async Task StartCheckoutAsync_ShouldReturnTheStripeUrlAndSaveAPendingPayment()
    {
        Order order = OnlineOrder();
        Payment? saved = null;
        _payments.Add(Arg.Do<Payment>(p => saved = p));
        _stripe.CreateCheckoutSessionAsync(Arg.Any<StripeCheckoutRequest>(), Arg.Any<CancellationToken>())
            .Returns(Session(order, isPaid: false));

        ServiceResult<string> result = await _service.StartCheckoutAsync(order.Id, _customerId, SuccessUrl, CancelUrl);

        result.Value.ShouldBe(StripeUrl);
        saved.ShouldNotBeNull();
        saved.ProviderSessionId.ShouldBe(SessionId);
        saved.Status.ShouldBe(PaymentAttemptStatus.Pending);
        saved.Amount.ShouldBe(order.Total);
        await _payments.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _outbox.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task StartCheckoutAsync_ShouldSendOneLinePerItemWithTheExtrasInCents()
    {
        Order order = OnlineOrder();
        StripeCheckoutRequest? sent = null;
        _stripe.CreateCheckoutSessionAsync(Arg.Do<StripeCheckoutRequest>(r => sent = r), Arg.Any<CancellationToken>())
            .Returns(Session(order, isPaid: false));

        await _service.StartCheckoutAsync(order.Id, _customerId, SuccessUrl, CancelUrl);

        sent.ShouldNotBeNull();
        sent.OrderId.ShouldBe(order.Id);
        sent.OrderNumber.ShouldBe("FO-1000");
        sent.CustomerEmail.ShouldBe("sara@example.com");
        sent.SuccessUrl.ShouldBe(SuccessUrl);
        sent.CancelUrl.ShouldBe(CancelUrl);
        sent.Lines.ShouldBe(
        [
            new StripeCheckoutLine("Chicken Burger", "With Bacon, Extra cheese", 1200, 2),
            new StripeCheckoutLine("Lemonade", null, 300, 1)
        ]);
        sent.Lines.Sum(l => l.UnitAmount * l.Quantity).ShouldBe(PaymentService.ToMinorUnits(order.Total));
    }

    [Fact]
    public async Task StartCheckoutAsync_ShouldReuseThePaymentRow_WhenTheCustomerTriesAgain()
    {
        Order order = OnlineOrder();
        order.Payment = new Payment
        {
            Id = Guid.NewGuid(), OrderId = order.Id, ProviderSessionId = "cs_test_old", Status = PaymentAttemptStatus.Failed
        };
        _stripe.CreateCheckoutSessionAsync(Arg.Any<StripeCheckoutRequest>(), Arg.Any<CancellationToken>())
            .Returns(Session(order, isPaid: false));

        ServiceResult<string> result = await _service.StartCheckoutAsync(order.Id, _customerId, SuccessUrl, CancelUrl);

        result.Succeeded.ShouldBeTrue();
        order.Payment.ProviderSessionId.ShouldBe(SessionId);
        order.Payment.Status.ShouldBe(PaymentAttemptStatus.Pending);
        _payments.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task StartCheckoutAsync_ShouldNotCallStripe_WhenTheOrderBelongsToSomeoneElse()
    {
        Order order = OnlineOrder();

        ServiceResult<string> result = await _service.StartCheckoutAsync(order.Id, Guid.NewGuid(), SuccessUrl, CancelUrl);

        result.Error.ShouldBe(OrderErrors.OrderNotFound);
        await _stripe.DidNotReceiveWithAnyArgs().CreateCheckoutSessionAsync(default!, default);
    }

    [Theory]
    [InlineData(PaymentMethod.Cash, PaymentStatus.CashOnDelivery, OrderStatus.Placed, nameof(PaymentErrors.NotOnline))]
    [InlineData(PaymentMethod.Online, PaymentStatus.Paid, OrderStatus.Placed, nameof(PaymentErrors.AlreadyPaid))]
    [InlineData(PaymentMethod.Online, PaymentStatus.Unpaid, OrderStatus.Cancelled, nameof(PaymentErrors.OrderClosed))]
    [InlineData(PaymentMethod.Online, PaymentStatus.Unpaid, OrderStatus.Rejected, nameof(PaymentErrors.OrderClosed))]
    public async Task StartCheckoutAsync_ShouldNotCallStripe_WhenTheOrderCantBePaidOnline(
        PaymentMethod method, PaymentStatus paymentStatus, OrderStatus status, string expectedError)
    {
        Order order = OnlineOrder();
        order.PaymentMethod = method;
        order.PaymentStatus = paymentStatus;
        order.Status = status;

        ServiceResult<string> result = await _service.StartCheckoutAsync(order.Id, _customerId, SuccessUrl, CancelUrl);

        result.Error!.Code.ShouldBe(expectedError);
        await _stripe.DidNotReceiveWithAnyArgs().CreateCheckoutSessionAsync(default!, default);
    }

    [Fact]
    public async Task StartCheckoutAsync_ShouldSaveNothing_WhenStripeIsUnavailable()
    {
        Order order = OnlineOrder();
        _stripe.CreateCheckoutSessionAsync(Arg.Any<StripeCheckoutRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new PaymentGatewayException("down", new InvalidOperationException()));

        ServiceResult<string> result = await _service.StartCheckoutAsync(order.Id, _customerId, SuccessUrl, CancelUrl);

        result.Error.ShouldBe(PaymentErrors.GatewayUnavailable);
        await _payments.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task ConfirmCheckoutAsync_ShouldMarkTheOrderPaidAndAddPaymentCompleted()
    {
        Order order = OnlineOrder();
        order.Payment = new Payment { Id = Guid.NewGuid(), OrderId = order.Id, ProviderSessionId = SessionId };
        PaymentCompleted? message = null;
        _outbox.Add(Arg.Do<MessageBase>(m => message = m as PaymentCompleted));
        _stripe.GetCheckoutSessionAsync(SessionId, Arg.Any<CancellationToken>()).Returns(Session(order, isPaid: true));

        PaymentConfirmation confirmation = await _service.ConfirmCheckoutAsync(SessionId, _customerId);

        confirmation.Succeeded.ShouldBeTrue();
        confirmation.Paid!.OrderNumber.ShouldBe("FO-1000");
        confirmation.Paid.Amount.ShouldBe(27.00m);
        order.PaymentStatus.ShouldBe(PaymentStatus.Paid);
        order.Payment.Status.ShouldBe(PaymentAttemptStatus.Succeeded);
        order.Payment.PaidAt.ShouldNotBeNull();
        message.ShouldNotBeNull();
        message.OrderId.ShouldBe(order.Id);
        message.PaymentId.ShouldBe(order.Payment.Id);
        message.Amount.ShouldBe(27.00m);
        message.Method.ShouldBe(PaymentMethod.Online);
        message.PaidAt.ShouldBe(order.Payment.PaidAt!.Value);
        message.CorrelationId.ShouldBe(order.Id);
        await _payments.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConfirmCheckoutAsync_ShouldAddNothingToTheOutbox_WhenTheOrderIsAlreadyPaid()
    {
        Order order = OnlineOrder();
        order.PaymentStatus = PaymentStatus.Paid;
        _stripe.GetCheckoutSessionAsync(SessionId, Arg.Any<CancellationToken>()).Returns(Session(order, isPaid: true));

        PaymentConfirmation confirmation = await _service.ConfirmCheckoutAsync(SessionId, _customerId);

        confirmation.Succeeded.ShouldBeTrue();
        _outbox.DidNotReceiveWithAnyArgs().Add(default!);
        await _payments.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task ConfirmCheckoutAsync_ShouldReturnNotPaid_WhenStripeSaysTheSessionIsNotPaid()
    {
        Order order = OnlineOrder();
        _stripe.GetCheckoutSessionAsync(SessionId, Arg.Any<CancellationToken>()).Returns(Session(order, isPaid: false));

        PaymentConfirmation confirmation = await _service.ConfirmCheckoutAsync(SessionId, _customerId);

        confirmation.Error.ShouldBe(PaymentErrors.NotPaid);
        confirmation.OrderId.ShouldBe(order.Id);
        order.PaymentStatus.ShouldBe(PaymentStatus.Unpaid);
        _outbox.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Theory]
    [InlineData(2600L, "usd")]
    [InlineData(2700L, "eur")]
    public async Task ConfirmCheckoutAsync_ShouldNotMarkPaid_WhenStripeChargedADifferentAmount(long amount, string currency)
    {
        Order order = OnlineOrder();
        _stripe.GetCheckoutSessionAsync(SessionId, Arg.Any<CancellationToken>())
            .Returns(Session(order, isPaid: true) with { AmountTotal = amount, Currency = currency });

        PaymentConfirmation confirmation = await _service.ConfirmCheckoutAsync(SessionId, _customerId);

        confirmation.Error.ShouldBe(PaymentErrors.AmountMismatch);
        order.PaymentStatus.ShouldBe(PaymentStatus.Unpaid);
        _outbox.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task ConfirmCheckoutAsync_ShouldReturnNotFound_WhenTheSessionIsForSomeoneElsesOrder()
    {
        Order order = OnlineOrder();
        _stripe.GetCheckoutSessionAsync(SessionId, Arg.Any<CancellationToken>()).Returns(Session(order, isPaid: true));

        PaymentConfirmation confirmation = await _service.ConfirmCheckoutAsync(SessionId, Guid.NewGuid());

        confirmation.Error.ShouldBe(OrderErrors.OrderNotFound);
        confirmation.OrderId.ShouldBeNull();
        order.PaymentStatus.ShouldBe(PaymentStatus.Unpaid);
    }

    [Fact]
    public async Task ConfirmCheckoutAsync_ShouldReadTheOrderAgainAndRetry_WhenSomeoneElseChangedItWhileSaving()
    {
        Order order = OnlineOrder();
        _stripe.GetCheckoutSessionAsync(SessionId, Arg.Any<CancellationToken>()).Returns(Session(order, isPaid: true));
        _payments.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => throw new DbUpdateConcurrencyException("changed"), _ => Task.CompletedTask);

        PaymentConfirmation confirmation = await _service.ConfirmCheckoutAsync(SessionId, _customerId);

        confirmation.Succeeded.ShouldBeTrue();
        _payments.Received(1).DiscardChanges();
        await _payments.Received(2).GetOrderForPaymentAsync(order.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleWebhookAsync_ShouldFail_WhenTheSignatureIsNotValid()
    {
        _stripe.ReadWebhookEvent("{}", "bad").Throws(new InvalidWebhookException("bad"));

        ServiceResult result = await _service.HandleWebhookAsync("{}", "bad");

        result.Error.ShouldBe(PaymentErrors.InvalidWebhook);
        await _payments.DidNotReceiveWithAnyArgs().GetOrderForPaymentAsync(default, default);
    }

    [Theory]
    [InlineData(PaymentService.SessionCompletedEvent)]
    [InlineData(PaymentService.AsyncPaymentSucceededEvent)]
    public async Task HandleWebhookAsync_ShouldMarkTheOrderPaid_WhenStripeSaysTheSessionIsPaid(string eventType)
    {
        Order order = OnlineOrder();
        _stripe.ReadWebhookEvent("{}", "sig").Returns(new StripeWebhookEvent(eventType, Session(order, isPaid: true)));

        ServiceResult result = await _service.HandleWebhookAsync("{}", "sig");

        result.Succeeded.ShouldBeTrue();
        order.PaymentStatus.ShouldBe(PaymentStatus.Paid);
        _outbox.Received(1).Add(Arg.Any<PaymentCompleted>());
    }

    [Fact]
    public async Task StartCheckoutAsync_ShouldSendTheOpenSessionAgain_WhenTheCustomerAlreadyStartedPaying()
    {
        Order order = OnlineOrder();
        order.Payment = new Payment
        {
            Id = Guid.NewGuid(), OrderId = order.Id, ProviderSessionId = SessionId, Status = PaymentAttemptStatus.Pending
        };
        _stripe.GetCheckoutSessionAsync(SessionId, Arg.Any<CancellationToken>())
            .Returns(new StripeCheckoutSession(SessionId, StripeUrl, false, 2700, "usd", order.Id) { IsOpen = true });

        ServiceResult<string> result = await _service.StartCheckoutAsync(order.Id, _customerId, SuccessUrl, CancelUrl);

        result.Value.ShouldBe(StripeUrl);
        await _stripe.DidNotReceiveWithAnyArgs().CreateCheckoutSessionAsync(default!, default);
    }

    [Fact]
    public async Task StartCheckoutAsync_ShouldStartANewSession_WhenThePendingOneIsNoLongerOpen()
    {
        Order order = OnlineOrder();
        order.Payment = new Payment
        {
            Id = Guid.NewGuid(), OrderId = order.Id, ProviderSessionId = "cs_test_old", Status = PaymentAttemptStatus.Pending
        };
        _stripe.GetCheckoutSessionAsync("cs_test_old", Arg.Any<CancellationToken>())
            .Returns(new StripeCheckoutSession("cs_test_old", null, false, 2700, "usd", order.Id) { IsOpen = false });
        _stripe.CreateCheckoutSessionAsync(Arg.Any<StripeCheckoutRequest>(), Arg.Any<CancellationToken>())
            .Returns(Session(order, isPaid: false));

        ServiceResult<string> result = await _service.StartCheckoutAsync(order.Id, _customerId, SuccessUrl, CancelUrl);

        result.Value.ShouldBe(StripeUrl);
        order.Payment.ProviderSessionId.ShouldBe(SessionId);
    }

    [Fact]
    public async Task ConfirmCheckoutAsync_ShouldReturnNotFound_WhenStripeHasNoSuchSession()
    {
        _stripe.GetCheckoutSessionAsync("cs_test_bogus", Arg.Any<CancellationToken>())
            .Throws(new PaymentSessionNotFoundException("cs_test_bogus", new Exception()));

        PaymentConfirmation confirmation = await _service.ConfirmCheckoutAsync("cs_test_bogus", _customerId);

        confirmation.OrderId.ShouldBeNull();
        confirmation.Error.ShouldBe(OrderErrors.OrderNotFound);
    }

    [Fact]
    public async Task CloseCheckoutAsync_ShouldExpireTheOpenSession_WhenTheOrderHasAPendingPayment()
    {
        Order order = OnlineOrder();
        order.Payment = new Payment
        {
            Id = Guid.NewGuid(), OrderId = order.Id, ProviderSessionId = SessionId, Status = PaymentAttemptStatus.Pending
        };

        await _service.CloseCheckoutAsync(order.Id);

        await _stripe.Received(1).ExpireCheckoutSessionAsync(SessionId, Arg.Any<CancellationToken>());
        order.Payment.Status.ShouldBe(PaymentAttemptStatus.Failed);
        await _payments.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CloseCheckoutAsync_ShouldDoNothing_WhenTheOrderHasNoPendingPayment()
    {
        Order order = OnlineOrder();

        await _service.CloseCheckoutAsync(order.Id);

        await _stripe.DidNotReceiveWithAnyArgs().ExpireCheckoutSessionAsync(default!, default);
        await _payments.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task CloseCheckoutAsync_ShouldKeepThePaymentPending_WhenStripeIsUnavailable()
    {
        Order order = OnlineOrder();
        order.Payment = new Payment
        {
            Id = Guid.NewGuid(), OrderId = order.Id, ProviderSessionId = SessionId, Status = PaymentAttemptStatus.Pending
        };
        _stripe.ExpireCheckoutSessionAsync(SessionId, Arg.Any<CancellationToken>())
            .Throws(new PaymentGatewayException("down", new Exception()));

        await _service.CloseCheckoutAsync(order.Id);

        order.Payment.Status.ShouldBe(PaymentAttemptStatus.Pending);
        await _payments.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task HandleWebhookAsync_ShouldMarkThePendingPaymentFailed_WhenTheSessionExpired()
    {
        Order order = OnlineOrder();
        order.Payment = new Payment
        {
            Id = Guid.NewGuid(), OrderId = order.Id, ProviderSessionId = SessionId, Status = PaymentAttemptStatus.Pending
        };
        _stripe.ReadWebhookEvent("{}", "sig")
            .Returns(new StripeWebhookEvent(PaymentService.SessionExpiredEvent, Session(order, isPaid: false)));

        ServiceResult result = await _service.HandleWebhookAsync("{}", "sig");

        result.Succeeded.ShouldBeTrue();
        order.Payment.Status.ShouldBe(PaymentAttemptStatus.Failed);
        order.PaymentStatus.ShouldBe(PaymentStatus.Unpaid);
    }

    [Fact]
    public async Task GetFailedAsync_ShouldOfferATry_OnlyWhileTheOrderCanStillBePaid()
    {
        Order order = OnlineOrder();

        PaymentFailedViewModel? open = await _service.GetFailedAsync(order.Id, _customerId);
        order.Status = OrderStatus.Cancelled;
        PaymentFailedViewModel? cancelled = await _service.GetFailedAsync(order.Id, _customerId);

        open!.CanRetry.ShouldBeTrue();
        open.Message.ShouldBe(PaymentErrors.NotPaid.Message);
        cancelled!.CanRetry.ShouldBeFalse();
        cancelled.Message.ShouldBe(PaymentErrors.OrderClosed.Message);
    }

    [Theory]
    [InlineData("27.00", 2700L)]
    [InlineData("9.99", 999L)]
    [InlineData("0.005", 1L)]
    public void ToMinorUnits_ShouldTurnDollarsIntoCents(string amount, long cents)
    {
        PaymentService.ToMinorUnits(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)).ShouldBe(cents);
    }

    private Order OnlineOrder()
    {
        Guid orderId = Guid.NewGuid();
        Guid burgerId = Guid.NewGuid();
        Order order = new()
        {
            Id = orderId,
            OrderNumber = "FO-1000",
            CustomerId = _customerId,
            Customer = new ApplicationUser { Id = _customerId, Email = "sara@example.com" },
            DeliveryType = DeliveryType.Delivery,
            PaymentMethod = PaymentMethod.Online,
            PaymentStatus = PaymentStatus.Unpaid,
            Status = OrderStatus.Placed,
            Total = 27.00m,
            Items =
            [
                new OrderItem
                {
                    Id = burgerId,
                    OrderId = orderId,
                    Name = "Chicken Burger",
                    UnitPrice = 9.50m,
                    Quantity = 2,
                    Extras =
                    [
                        new OrderItemExtra { Id = Guid.NewGuid(), OrderItemId = burgerId, Name = "Extra cheese", Price = 1.00m },
                        new OrderItemExtra { Id = Guid.NewGuid(), OrderItemId = burgerId, Name = "Bacon", Price = 1.50m }
                    ]
                },
                new OrderItem { Id = Guid.NewGuid(), OrderId = orderId, Name = "Lemonade", UnitPrice = 3.00m, Quantity = 1 }
            ]
        };
        _payments.GetOrderForPaymentAsync(orderId, Arg.Any<CancellationToken>()).Returns(order);
        return order;
    }

    private static StripeCheckoutSession Session(Order order, bool isPaid) =>
        new(SessionId, StripeUrl, isPaid, PaymentService.ToMinorUnits(order.Total), "usd", order.Id);
}
