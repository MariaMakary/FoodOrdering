using Admin.Web.Hubs;
using Admin.Web.Models.Entities;
using Admin.Web.Models.ViewModels;
using Admin.Web.Repositories;
using Admin.Web.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shared.Contracts.Enums;
using Shared.Contracts.Formatting;
using Shared.Contracts.Messages;
using Shared.Persistence.Outbox;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class OrderServiceTests
{
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IOutbox _outbox = Substitute.For<IOutbox>();
    private readonly IAdminNotifier _notifier = Substitute.For<IAdminNotifier>();
    private readonly OrderService _service;

    public OrderServiceTests()
    {
        _service = new OrderService(_orders, _outbox, _notifier, RestaurantTime.FromId("Asia/Beirut"), NullLogger<OrderService>.Instance);
    }

    [Fact]
    public async Task CreateFromMessageAsync_ShouldAddAPlacedOrderWithTheSameIdAndSave()
    {
        OrderPlaced message = CreateMessage(PaymentMethod.Online);

        await _service.CreateFromMessageAsync(message);

        Order order = AddedOrder();
        order.Id.ShouldBe(message.OrderId);
        order.OrderNumber.ShouldBe(message.OrderNumber);
        order.CustomerName.ShouldBe(message.CustomerName);
        order.Address.ShouldBe(message.Address);
        order.Status.ShouldBe(OrderStatus.Placed);
        order.Total.ShouldBe(message.Total);
        order.PlacedAt.ShouldBe(message.PlacedAt);
        await _orders.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateFromMessageAsync_ShouldCopyEveryItemAndExtra()
    {
        OrderPlaced message = CreateMessage(PaymentMethod.Online);

        await _service.CreateFromMessageAsync(message);

        OrderItem item = AddedOrder().Items.ShouldHaveSingleItem();
        item.MenuItemId.ShouldBe(message.Items[0].MenuItemId);
        item.Name.ShouldBe("Chicken Burger");
        item.UnitPrice.ShouldBe(9.50m);
        item.Quantity.ShouldBe(2);
        item.Extras.Select(e => (e.Name, e.Price)).ShouldBe([("Extra cheese", 1.00m), ("Bacon", 1.50m)]);
    }

    [Fact]
    public async Task CreateFromMessageAsync_ShouldAddOnePlacedStatusHistoryRowAtThePlacedTime()
    {
        OrderPlaced message = CreateMessage(PaymentMethod.Online);

        await _service.CreateFromMessageAsync(message);

        OrderStatusHistory history = AddedOrder().StatusHistory.ShouldHaveSingleItem();
        history.Status.ShouldBe(OrderStatus.Placed);
        history.ChangedAt.ShouldBe(message.PlacedAt);
        history.ChangedByUserId.ShouldBeNull();
    }

    [Theory]
    [InlineData(PaymentMethod.Cash, PaymentStatus.CashOnDelivery)]
    [InlineData(PaymentMethod.Online, PaymentStatus.Unpaid)]
    public async Task CreateFromMessageAsync_ShouldSetThePaymentStatusFromThePaymentMethod(PaymentMethod method, PaymentStatus expected)
    {
        await _service.CreateFromMessageAsync(CreateMessage(method));

        AddedOrder().PaymentStatus.ShouldBe(expected);
    }

    [Fact]
    public async Task CreateFromMessageAsync_ShouldDoNothing_WhenTheOrderAlreadyExists()
    {
        OrderPlaced message = CreateMessage(PaymentMethod.Cash);
        _orders.ExistsAsync(message.OrderId, Arg.Any<CancellationToken>()).Returns(true);

        await _service.CreateFromMessageAsync(message);

        _orders.DidNotReceive().Add(Arg.Any<Order>());
        await _orders.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private Order AddedOrder() =>
        _orders.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(IOrderRepository.Add))
            .GetArguments()[0]
            .ShouldBeOfType<Order>();

    private static OrderPlaced CreateMessage(PaymentMethod paymentMethod)
    {
        Guid orderId = Guid.NewGuid();
        return new OrderPlaced
        {
            CorrelationId = orderId,
            OrderId = orderId,
            OrderNumber = "FO-1042",
            CustomerId = Guid.NewGuid(),
            CustomerName = "Sara Haddad",
            CustomerPhone = "+961 70 123 456",
            DeliveryType = DeliveryType.Delivery,
            Address = "Hamra Street, Beirut",
            Notes = "Please ring twice",
            PaymentMethod = paymentMethod,
            Items =
            [
                new OrderItemDto
                {
                    MenuItemId = Guid.NewGuid(),
                    Name = "Chicken Burger",
                    UnitPrice = 9.50m,
                    Quantity = 2,
                    Extras = [new ExtraDto { Name = "Extra cheese", Price = 1.00m }, new ExtraDto { Name = "Bacon", Price = 1.50m }]
                }
            ],
            Total = 24.00m,
            PlacedAt = new DateTime(2026, 11, 24, 12, 30, 0, DateTimeKind.Utc)
        };
    }

    [Fact]
    public async Task CreateFromMessageAsync_ShouldSendTheNewOrderCardToStaffAfterSaving()
    {
        OrderPlaced message = CreateMessage(PaymentMethod.Online);

        await _service.CreateFromMessageAsync(message);

        Received.InOrder(() =>
        {
            _orders.SaveChangesAsync(Arg.Any<CancellationToken>());
            _notifier.NewOrderAsync(Arg.Any<OrderCardViewModel>(), Arg.Any<CancellationToken>());
        });
        OrderCardViewModel card = (OrderCardViewModel)_notifier.ReceivedCalls().Single(c => c.GetMethodInfo().Name == nameof(IAdminNotifier.NewOrderAsync)).GetArguments()[0]!;
        card.Id.ShouldBe(message.OrderId);
        card.OrderNumber.ShouldBe("FO-1042");
        card.CustomerName.ShouldBe("Sara Haddad");
        card.ItemsSummary.ShouldBe("2× Chicken Burger");
        card.Status.ShouldBe(OrderStatus.Placed);
        card.IsPaid.ShouldBeFalse();
    }

    [Fact]
    public async Task CreateFromMessageAsync_ShouldNotSendANewOrder_WhenTheOrderAlreadyExists()
    {
        OrderPlaced message = CreateMessage(PaymentMethod.Cash);
        _orders.ExistsAsync(message.OrderId, Arg.Any<CancellationToken>()).Returns(true);

        await _service.CreateFromMessageAsync(message);

        await _notifier.DidNotReceiveWithAnyArgs().NewOrderAsync(default!, default);
    }

    [Fact]
    public async Task CreateFromMessageAsync_ShouldStillSucceed_WhenTheLiveUpdateFails()
    {
        _notifier.NewOrderAsync(Arg.Any<OrderCardViewModel>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("hub down")));

        await Should.NotThrowAsync(() => _service.CreateFromMessageAsync(CreateMessage(PaymentMethod.Online)));

        await _orders.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetActiveOrdersAsync_ShouldReturnOneColumnPerActiveStatusWithItsOrders()
    {
        var placed = new Order { Id = Guid.NewGuid(), OrderNumber = "FO-1", Status = OrderStatus.Placed };
        var ready = new Order { Id = Guid.NewGuid(), OrderNumber = "FO-2", Status = OrderStatus.Ready, PaymentStatus = PaymentStatus.Paid };
        _orders.GetActiveAsync(Arg.Any<IReadOnlyCollection<OrderStatus>>(), Arg.Any<CancellationToken>()).Returns([placed, ready]);

        OrderBoardViewModel board = await _service.GetActiveOrdersAsync();

        board.Columns.Select(c => c.Status).ShouldBe(
            [OrderStatus.Placed, OrderStatus.Accepted, OrderStatus.Preparing, OrderStatus.Ready, OrderStatus.OutForDelivery]);
        board.Columns.Single(c => c.Status == OrderStatus.Placed).Orders.ShouldHaveSingleItem().OrderNumber.ShouldBe("FO-1");
        board.Columns.Single(c => c.Status == OrderStatus.Ready).Orders.ShouldHaveSingleItem().IsPaid.ShouldBeTrue();
        board.Columns.Single(c => c.Status == OrderStatus.OutForDelivery).Title.ShouldBe("Out for delivery");
        OrderBoardColumnViewModel placedColumn = board.Columns.Single(c => c.Status == OrderStatus.Placed);
        placedColumn.Title.ShouldBe("New");
        placedColumn.EmptyText.ShouldBe("No new orders. Nice and calm.");
        placedColumn.LateAfterMinutes.ShouldBe(5);
        board.Columns.Single(c => c.Status == OrderStatus.Preparing).Title.ShouldBe("Cooking");
    }

    [Fact]
    public async Task AcceptAsync_ShouldAcceptSetTheEtaRecordTheStaffAndQueueOneOrderStatusChanged()
    {
        Order order = GivenOrder(OrderStatus.Placed);
        Guid staffId = Guid.NewGuid();
        DateTime before = DateTime.UtcNow;

        ServiceResult result = await _service.AcceptAsync(order.Id, 30, staffId);

        result.Succeeded.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.Accepted);
        order.EstimatedDeliveryTime.ShouldNotBeNull().ShouldBeInRange(before.AddMinutes(30), DateTime.UtcNow.AddMinutes(30));
        OrderStatusHistory history = AddedHistory();
        history.Status.ShouldBe(OrderStatus.Accepted);
        history.ChangedByUserId.ShouldBe(staffId);
        OrderStatusChanged sent = SentStatusChange();
        sent.OrderId.ShouldBe(order.Id);
        sent.CorrelationId.ShouldBe(order.Id);
        sent.NewStatus.ShouldBe(OrderStatus.Accepted);
        sent.EstimatedDeliveryTime.ShouldBe(order.EstimatedDeliveryTime);
        sent.Reason.ShouldBeNull();
        sent.ChangedAt.ShouldBe(history.ChangedAt);
        Received.InOrder(() =>
        {
            _orders.TrySaveChangesAsync(Arg.Any<CancellationToken>());
            _notifier.OrderUpdatedAsync(order.Id, OrderStatus.Accepted, false, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task AcceptAsync_ShouldRefuseWithAClearMessage_WhenTheCustomerAlreadyCancelled()
    {
        Order order = GivenOrder(OrderStatus.Cancelled);

        ServiceResult result = await _service.AcceptAsync(order.Id, 30, Guid.NewGuid());

        result.Error.ShouldBe(OrderErrors.CancelledByCustomer);
        result.Error!.Message.ShouldBe("Order was cancelled by the customer.");
        ShouldHaveChangedNothing(order, OrderStatus.Cancelled);
    }

    [Fact]
    public async Task RejectAsync_ShouldRefuse_WhenTheCustomerAlreadyCancelled()
    {
        Order order = GivenOrder(OrderStatus.Cancelled);

        ServiceResult result = await _service.RejectAsync(order.Id, "Out of chicken", Guid.NewGuid());

        result.Error.ShouldBe(OrderErrors.CancelledByCustomer);
        ShouldHaveChangedNothing(order, OrderStatus.Cancelled);
    }

    [Fact]
    public async Task AcceptAsync_ShouldRefuse_WhenTheOnlinePaymentHasNotArrived()
    {
        Order order = GivenOrder(OrderStatus.Placed, PaymentMethod.Online, PaymentStatus.Unpaid);

        ServiceResult result = await _service.AcceptAsync(order.Id, 30, Guid.NewGuid());

        result.Error.ShouldBe(OrderErrors.AwaitingOnlinePayment);
        ShouldHaveChangedNothing(order, OrderStatus.Placed);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(241)]
    public async Task AcceptAsync_ShouldRefuse_WhenTheEstimateIsOutOfRange(int minutes)
    {
        Order order = GivenOrder(OrderStatus.Placed);

        ServiceResult result = await _service.AcceptAsync(order.Id, minutes, Guid.NewGuid());

        result.Error.ShouldBe(OrderErrors.InvalidEstimate);
        ShouldHaveChangedNothing(order, OrderStatus.Placed);
    }

    [Theory]
    [InlineData(OrderStatus.Accepted)]
    [InlineData(OrderStatus.Ready)]
    public async Task AcceptAsync_ShouldRefuse_WhenTheOrderIsNoLongerPlaced(OrderStatus status)
    {
        Order order = GivenOrder(status);

        ServiceResult result = await _service.AcceptAsync(order.Id, 30, Guid.NewGuid());

        result.Error.ShouldBe(OrderErrors.NotPlaced);
        ShouldHaveChangedNothing(order, status);
    }

    [Fact]
    public async Task AcceptAsync_ShouldReturnNotFound_WhenTheOrderDoesNotExist()
    {
        ServiceResult result = await _service.AcceptAsync(Guid.NewGuid(), 30, Guid.NewGuid());

        result.Error.ShouldBe(OrderErrors.OrderNotFound);
    }

    [Fact]
    public async Task RejectAsync_ShouldRejectAndSendTheReason()
    {
        Order order = GivenOrder(OrderStatus.Placed);

        ServiceResult result = await _service.RejectAsync(order.Id, "  Out of chicken  ", Guid.NewGuid());

        result.Succeeded.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.Rejected);
        AddedHistory().Note.ShouldBe("Out of chicken");
        SentStatusChange().Reason.ShouldBe("Out of chicken");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task RejectAsync_ShouldRefuse_WhenThereIsNoReason(string? reason)
    {
        Order order = GivenOrder(OrderStatus.Placed);

        ServiceResult result = await _service.RejectAsync(order.Id, reason, Guid.NewGuid());

        result.Error.ShouldBe(OrderErrors.ReasonRequired);
        ShouldHaveChangedNothing(order, OrderStatus.Placed);
    }

    [Theory]
    [InlineData(OrderStatus.Accepted, OrderStatus.Preparing)]
    [InlineData(OrderStatus.Preparing, OrderStatus.Ready)]
    [InlineData(OrderStatus.Ready, OrderStatus.OutForDelivery)]
    [InlineData(OrderStatus.OutForDelivery, OrderStatus.Delivered)]
    public async Task MoveToNextStatusAsync_ShouldGoOneStepAndQueueOneOrderStatusChanged(OrderStatus current, OrderStatus next)
    {
        Order order = GivenOrder(current);

        ServiceResult result = await _service.MoveToNextStatusAsync(order.Id, Guid.NewGuid());

        result.Succeeded.ShouldBeTrue();
        order.Status.ShouldBe(next);
        SentStatusChange().NewStatus.ShouldBe(next);
    }

    [Fact]
    public async Task MoveToNextStatusAsync_ShouldSkipOutForDelivery_WhenTheOrderIsForPickup()
    {
        Order order = GivenOrder(OrderStatus.Ready, deliveryType: DeliveryType.Pickup);

        await _service.MoveToNextStatusAsync(order.Id, Guid.NewGuid());

        order.Status.ShouldBe(OrderStatus.Delivered);
    }

    [Fact]
    public async Task MoveToNextStatusAsync_ShouldKeepTheEtaInTheMessage_WhenTheOrderMovesOn()
    {
        Order order = GivenOrder(OrderStatus.Accepted);
        order.EstimatedDeliveryTime = new DateTime(2026, 11, 30, 13, 15, 0, DateTimeKind.Utc);

        await _service.MoveToNextStatusAsync(order.Id, Guid.NewGuid());

        SentStatusChange().EstimatedDeliveryTime.ShouldBe(order.EstimatedDeliveryTime);
    }

    [Fact]
    public async Task MoveToNextStatusAsync_ShouldMarkACashOrderPaid_WhenItIsDelivered()
    {
        Order order = GivenOrder(OrderStatus.OutForDelivery, PaymentMethod.Cash, PaymentStatus.CashOnDelivery);

        await _service.MoveToNextStatusAsync(order.Id, Guid.NewGuid());

        order.PaymentStatus.ShouldBe(PaymentStatus.Paid);
        await _notifier.Received(1).OrderUpdatedAsync(order.Id, OrderStatus.Delivered, true, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(OrderStatus.Placed)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Rejected)]
    public async Task MoveToNextStatusAsync_ShouldRefuse_WhenThereIsNoNextStepForStaff(OrderStatus status)
    {
        Order order = GivenOrder(status);

        ServiceResult result = await _service.MoveToNextStatusAsync(order.Id, Guid.NewGuid());

        result.Succeeded.ShouldBeFalse();
        ShouldHaveChangedNothing(order, status);
    }

    [Fact]
    public async Task MoveToNextStatusAsync_ShouldReturnTheRefreshMessageAndTellNobody_WhenSomeoneElseChangedTheOrder()
    {
        Order order = GivenOrder(OrderStatus.Accepted);
        _orders.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(false);

        ServiceResult result = await _service.MoveToNextStatusAsync(order.Id, Guid.NewGuid());

        result.Error.ShouldBe(OrderErrors.ChangedBySomeoneElse);
        result.Error!.Message.ShouldBe("This order was just changed by someone else, please refresh.");
        await _notifier.DidNotReceiveWithAnyArgs().OrderUpdatedAsync(default, default, default, default);
    }

    [Fact]
    public async Task CreateFromMessageAsync_ShouldSendTheNewPendingCount_AfterSavingANewOrder()
    {
        _orders.CountPendingAsync(Arg.Any<CancellationToken>()).Returns(4);

        await _service.CreateFromMessageAsync(CreateMessage(PaymentMethod.Online));

        await _notifier.Received(1).PendingCountChangedAsync(4, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateFromMessageAsync_ShouldNotSendThePendingCount_WhenTheOrderAlreadyExists()
    {
        OrderPlaced message = CreateMessage(PaymentMethod.Cash);
        _orders.ExistsAsync(message.OrderId, Arg.Any<CancellationToken>()).Returns(true);

        await _service.CreateFromMessageAsync(message);

        await _notifier.DidNotReceiveWithAnyArgs().PendingCountChangedAsync(default, default);
    }

    [Fact]
    public async Task AcceptAsync_ShouldSendTheNewPendingCount_AfterSaving()
    {
        Order order = GivenOrder(OrderStatus.Placed);
        _orders.CountPendingAsync(Arg.Any<CancellationToken>()).Returns(1);

        await _service.AcceptAsync(order.Id, 30, Guid.NewGuid());

        Received.InOrder(() =>
        {
            _orders.TrySaveChangesAsync(Arg.Any<CancellationToken>());
            _notifier.PendingCountChangedAsync(1, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task RejectAsync_ShouldSendTheNewPendingCount_AfterSaving()
    {
        Order order = GivenOrder(OrderStatus.Placed);

        await _service.RejectAsync(order.Id, "Out of chicken", Guid.NewGuid());

        await _notifier.Received(1).PendingCountChangedAsync(0, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MoveToNextStatusAsync_ShouldNotSendThePendingCount_BecauseTheOrderWasNotPending()
    {
        Order order = GivenOrder(OrderStatus.Accepted);

        await _service.MoveToNextStatusAsync(order.Id, Guid.NewGuid());

        await _notifier.DidNotReceiveWithAnyArgs().PendingCountChangedAsync(default, default);
    }

    [Fact]
    public async Task AcceptAsync_ShouldNotSendThePendingCount_WhenSomeoneElseChangedTheOrder()
    {
        Order order = GivenOrder(OrderStatus.Placed);
        _orders.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(false);

        await _service.AcceptAsync(order.Id, 30, Guid.NewGuid());

        await _notifier.DidNotReceiveWithAnyArgs().PendingCountChangedAsync(default, default);
    }

    private Order GivenOrder(
        OrderStatus status,
        PaymentMethod paymentMethod = PaymentMethod.Cash,
        PaymentStatus paymentStatus = PaymentStatus.CashOnDelivery,
        DeliveryType deliveryType = DeliveryType.Delivery)
    {
        var order = new Order
        {
            Id = Guid.NewGuid(),
            Status = status,
            PaymentMethod = paymentMethod,
            PaymentStatus = paymentStatus,
            DeliveryType = deliveryType
        };
        _orders.GetOrderAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _orders.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(true);
        return order;
    }

    private void ShouldHaveChangedNothing(Order order, OrderStatus status)
    {
        order.Status.ShouldBe(status);
        _orders.DidNotReceive().AddHistory(Arg.Any<OrderStatusHistory>());
        _outbox.DidNotReceive().Add(Arg.Any<MessageBase>());
        _orders.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private OrderStatusHistory AddedHistory() =>
        _orders.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(IOrderRepository.AddHistory))
            .GetArguments()[0]
            .ShouldBeOfType<OrderStatusHistory>();

    private OrderStatusChanged SentStatusChange() =>
        _outbox.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(IOutbox.Add))
            .GetArguments()[0]
            .ShouldBeOfType<OrderStatusChanged>();

    [Fact]
    public async Task GetHistoryAsync_ShouldFilterByRestaurantDays_WhenGivenADateRange()
    {
        _orders.CountHistoryAsync(Arg.Any<OrderHistoryFilter>(), Arg.Any<CancellationToken>()).Returns(0);

        await _service.GetHistoryAsync(null, new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 2), null, 1);

        await _orders.Received(1).CountHistoryAsync(
            Arg.Is<OrderHistoryFilter>(f =>
                f.PlacedFromUtc == new DateTime(2026, 12, 1, 22, 0, 0, DateTimeKind.Utc)
                && f.PlacedBeforeUtc == new DateTime(2026, 12, 2, 22, 0, 0, DateTimeKind.Utc)),
            Arg.Any<CancellationToken>());
    }
}
