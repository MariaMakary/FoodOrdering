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
    [InlineData(OrderStatus.Preparing, "Start cooking")]
    [InlineData(OrderStatus.Ready, "Mark ready")]
    [InlineData(OrderStatus.OutForDelivery, "Send out")]
    [InlineData(OrderStatus.Delivered, "Delivered")]
    public void NextActionLabelOf_ShouldNameTheKitchenStep(OrderStatus next, string expected)
    {
        OrderCards.NextActionLabelOf(next).ShouldBe(expected);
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
