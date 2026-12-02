using Admin.Web.Models.Entities;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class OrderCardsTests
{
    [Fact]
    public void From_ShouldListEachItemWithItsQuantityAndExtras()
    {
        Order order = CreateOrder(PaymentMethod.Online, PaymentStatus.Paid);

        OrderCardViewModel card = OrderCards.From(order);

        card.ItemsSummary.ShouldBe("2× Chicken Burger, 1× Mint Lemonade");
        card.Items.Count.ShouldBe(2);
        card.Items[0].Quantity.ShouldBe(2);
        card.Items[0].Name.ShouldBe("Chicken Burger");
        card.Items[0].Extras.ShouldBe("Extra cheese, Bacon");
        card.Items[1].Extras.ShouldBeEmpty();
    }

    [Fact]
    public void From_ShouldCopyThePaymentMethodAndDeliveryType()
    {
        Order order = CreateOrder(PaymentMethod.Cash, PaymentStatus.CashOnDelivery);

        OrderCardViewModel card = OrderCards.From(order);

        card.PaymentMethod.ShouldBe(PaymentMethod.Cash);
        card.DeliveryType.ShouldBe(DeliveryType.Pickup);
        card.IsPaid.ShouldBeFalse();
        card.IsAwaitingPayment.ShouldBeFalse();
    }

    [Theory]
    [InlineData(PaymentMethod.Online, PaymentStatus.Unpaid, true)]
    [InlineData(PaymentMethod.Online, PaymentStatus.Paid, false)]
    [InlineData(PaymentMethod.Cash, PaymentStatus.CashOnDelivery, false)]
    [InlineData(PaymentMethod.Cash, PaymentStatus.Paid, false)]
    public void From_ShouldMarkTheCardAwaitingPayment_OnlyWhenAnOnlineOrderIsNotPaidYet(
        PaymentMethod method,
        PaymentStatus status,
        bool expected)
    {
        OrderCards.From(CreateOrder(method, status)).IsAwaitingPayment.ShouldBe(expected);
    }

    [Theory]
    [InlineData(OrderStatus.Placed, "New")]
    [InlineData(OrderStatus.Accepted, "Accepted")]
    [InlineData(OrderStatus.Preparing, "Cooking")]
    [InlineData(OrderStatus.Ready, "Ready")]
    [InlineData(OrderStatus.OutForDelivery, "Out for delivery")]
    public void BoardTitleOf_ShouldUseTheKitchenNames(OrderStatus status, string expected)
    {
        OrderCards.BoardTitleOf(status).ShouldBe(expected);
    }

    [Fact]
    public void EmptyTextOf_ShouldHaveATextForEveryBoardColumn()
    {
        foreach (OrderStatus status in OrderCards.ActiveStatuses)
        {
            OrderCards.EmptyTextOf(status).ShouldNotBeNullOrWhiteSpace();
        }
    }

    [Theory]
    [InlineData(OrderStatus.Placed, 5)]
    [InlineData(OrderStatus.Accepted, 10)]
    [InlineData(OrderStatus.Preparing, 25)]
    [InlineData(OrderStatus.Ready, 30)]
    [InlineData(OrderStatus.OutForDelivery, 45)]
    public void LateAfterMinutesOf_ShouldGiveEachColumnItsOwnLimit(OrderStatus status, int expected)
    {
        OrderCards.LateAfterMinutesOf(status).ShouldBe(expected);
    }

    [Theory]
    [InlineData(OrderStatus.Accepted, DeliveryType.Delivery, "Start cooking")]
    [InlineData(OrderStatus.Accepted, DeliveryType.Pickup, "Start cooking")]
    [InlineData(OrderStatus.Preparing, DeliveryType.Delivery, "Mark ready")]
    [InlineData(OrderStatus.Preparing, DeliveryType.Pickup, "Mark ready")]
    [InlineData(OrderStatus.Ready, DeliveryType.Delivery, "Send out")]
    [InlineData(OrderStatus.Ready, DeliveryType.Pickup, "Picked up")]
    [InlineData(OrderStatus.OutForDelivery, DeliveryType.Delivery, "Mark delivered")]
    public void NextActionLabelOf_ShouldNameTheNextKitchenStep(OrderStatus current, DeliveryType deliveryType, string expected)
    {
        OrderCards.NextActionLabelOf(current, deliveryType).ShouldBe(expected);
    }

    [Theory]
    [InlineData(OrderStatus.Placed)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Rejected)]
    [InlineData(OrderStatus.Cancelled)]
    public void NextActionLabelOf_ShouldBeNull_WhenThereIsNoNextStep(OrderStatus current)
    {
        OrderCards.NextActionLabelOf(current, DeliveryType.Delivery).ShouldBeNull();
        OrderCards.NextActionLabelOf(current, DeliveryType.Pickup).ShouldBeNull();
    }

    [Fact]
    public void ActionsOf_ShouldCopyTheCardAndTheReturnUrl()
    {
        var card = new OrderCardViewModel
        {
            Id = Guid.NewGuid(),
            OrderNumber = "FO-1051",
            Status = OrderStatus.Placed,
            DeliveryType = DeliveryType.Pickup,
            IsAwaitingPayment = true
        };

        OrderActionsViewModel actions = OrderCards.ActionsOf(card, "/Orders/Board");

        actions.Id.ShouldBe(card.Id);
        actions.OrderNumber.ShouldBe("FO-1051");
        actions.Status.ShouldBe(OrderStatus.Placed);
        actions.DeliveryType.ShouldBe(DeliveryType.Pickup);
        actions.IsAwaitingPayment.ShouldBeTrue();
        actions.ReturnUrl.ShouldBe("/Orders/Board");
    }

    [Fact]
    public void ActionsOf_ShouldOfferOnlyAcceptAndReject_WhenTheOrderIsPlaced()
    {
        OrderActionsViewModel actions = OrderCards.ActionsOf(CreateCard(OrderStatus.Placed, DeliveryType.Delivery), "/Orders/Board");

        actions.CanAcceptOrReject.ShouldBeTrue();
        actions.NextActionLabel.ShouldBeNull();
        actions.IsFinal.ShouldBeFalse();
    }

    [Theory]
    [InlineData(OrderStatus.Accepted, DeliveryType.Delivery, "Start cooking")]
    [InlineData(OrderStatus.Preparing, DeliveryType.Pickup, "Mark ready")]
    [InlineData(OrderStatus.Ready, DeliveryType.Delivery, "Send out")]
    [InlineData(OrderStatus.Ready, DeliveryType.Pickup, "Picked up")]
    [InlineData(OrderStatus.OutForDelivery, DeliveryType.Delivery, "Mark delivered")]
    public void ActionsOf_ShouldOfferOnlyTheNextStep_WhenTheOrderIsInTheKitchen(
        OrderStatus status,
        DeliveryType deliveryType,
        string expected)
    {
        OrderActionsViewModel actions = OrderCards.ActionsOf(CreateCard(status, deliveryType), "/Orders/Board");

        actions.CanAcceptOrReject.ShouldBeFalse();
        actions.NextActionLabel.ShouldBe(expected);
        actions.IsFinal.ShouldBeFalse();
    }

    [Theory]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Rejected)]
    [InlineData(OrderStatus.Cancelled)]
    public void ActionsOf_ShouldOfferNoAction_WhenTheOrderIsFinal(OrderStatus status)
    {
        OrderActionsViewModel actions = OrderCards.ActionsOf(CreateCard(status, DeliveryType.Delivery), "/Orders/Board");

        actions.CanAcceptOrReject.ShouldBeFalse();
        actions.NextActionLabel.ShouldBeNull();
        actions.IsFinal.ShouldBeTrue();
    }

    [Theory]
    [InlineData(PaymentMethod.Online, PaymentStatus.Unpaid, true)]
    [InlineData(PaymentMethod.Online, PaymentStatus.Paid, false)]
    [InlineData(PaymentMethod.Cash, PaymentStatus.CashOnDelivery, false)]
    public void ActionsOf_ShouldUseTheDetailsPaymentAndReturnUrl_WhenGivenTheOrderDetails(
        PaymentMethod method,
        PaymentStatus paymentStatus,
        bool expectedAwaiting)
    {
        var details = new AdminOrderDetailsViewModel
        {
            Id = Guid.NewGuid(),
            OrderNumber = "FO-1046",
            Status = OrderStatus.Ready,
            DeliveryType = DeliveryType.Pickup,
            PaymentMethod = method,
            PaymentStatus = paymentStatus
        };
        string returnUrl = $"/Orders/Details/{details.Id}";

        OrderActionsViewModel actions = OrderCards.ActionsOf(details, returnUrl);

        actions.Id.ShouldBe(details.Id);
        actions.OrderNumber.ShouldBe("FO-1046");
        actions.IsAwaitingPayment.ShouldBe(expectedAwaiting);
        actions.ReturnUrl.ShouldBe(returnUrl);
        actions.NextActionLabel.ShouldBe("Picked up");
    }

    [Theory]
    [InlineData(true, PaymentMethod.Online, "Paid")]
    [InlineData(true, PaymentMethod.Cash, "Paid")]
    [InlineData(false, PaymentMethod.Cash, "Cash")]
    [InlineData(false, PaymentMethod.Online, "Awaiting")]
    public void PayStateOf_ShouldShowHowTheOrderIsPaid(bool isPaid, PaymentMethod method, string expected)
    {
        OrderCards.PayStateOf(isPaid, method).ShouldBe(expected);
    }

    [Fact]
    public void QuickEstimatedMinutes_ShouldIncludeTheDefaultAndStayWithinTheAllowedRange()
    {
        OrderCards.QuickEstimatedMinutes.ShouldContain(OrderCards.DefaultEstimatedMinutes);
        OrderCards.QuickEstimatedMinutes.ShouldAllBe(m => m >= OrderErrors.MinEstimatedMinutes && m <= OrderErrors.MaxEstimatedMinutes);
    }

    private static OrderCardViewModel CreateCard(OrderStatus status, DeliveryType deliveryType) => new()
    {
        Id = Guid.NewGuid(),
        OrderNumber = "FO-1051",
        Status = status,
        DeliveryType = deliveryType
    };

    private static Order CreateOrder(PaymentMethod method, PaymentStatus status) => new()
    {
        Id = Guid.NewGuid(),
        OrderNumber = "FO-1051",
        CustomerName = "Karim A.",
        DeliveryType = method == PaymentMethod.Cash ? DeliveryType.Pickup : DeliveryType.Delivery,
        PaymentMethod = method,
        PaymentStatus = status,
        Status = OrderStatus.Placed,
        Total = 31.50m,
        PlacedAt = new DateTime(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc),
        Items =
        [
            new OrderItem
            {
                Quantity = 2,
                Name = "Chicken Burger",
                Extras =
                [
                    new OrderItemExtra { Name = "Extra cheese" },
                    new OrderItemExtra { Name = "Bacon" }
                ]
            },
            new OrderItem { Quantity = 1, Name = "Mint Lemonade" }
        ]
    };
}
