using Admin.Web.Services;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class OrderStatusRulesTests
{
    private static readonly HashSet<(OrderStatus, OrderStatus)> AllowedForDelivery =
    [
        (OrderStatus.Placed, OrderStatus.Accepted),
        (OrderStatus.Placed, OrderStatus.Rejected),
        (OrderStatus.Accepted, OrderStatus.Preparing),
        (OrderStatus.Preparing, OrderStatus.Ready),
        (OrderStatus.Ready, OrderStatus.OutForDelivery),
        (OrderStatus.Ready, OrderStatus.Delivered),
        (OrderStatus.OutForDelivery, OrderStatus.Delivered)
    ];

    public static TheoryData<OrderStatus, OrderStatus> EveryPair()
    {
        var pairs = new TheoryData<OrderStatus, OrderStatus>();
        foreach (OrderStatus from in Enum.GetValues<OrderStatus>())
        {
            foreach (OrderStatus to in Enum.GetValues<OrderStatus>())
            {
                pairs.Add(from, to);
            }
        }

        return pairs;
    }

    [Theory]
    [MemberData(nameof(EveryPair))]
    public void CanChange_ShouldAllowOnlyTheChangesInTheDec001Table_WhenTheOrderIsForDelivery(OrderStatus from, OrderStatus to)
    {
        OrderStatusRules.CanChange(from, to, DeliveryType.Delivery).ShouldBe(AllowedForDelivery.Contains((from, to)));
    }

    [Theory]
    [MemberData(nameof(EveryPair))]
    public void CanChange_ShouldNeverAllowOutForDelivery_WhenTheOrderIsForPickup(OrderStatus from, OrderStatus to)
    {
        bool expected = AllowedForDelivery.Contains((from, to)) && to != OrderStatus.OutForDelivery;

        OrderStatusRules.CanChange(from, to, DeliveryType.Pickup).ShouldBe(expected);
    }

    [Theory]
    [InlineData(OrderStatus.Accepted, OrderStatus.Preparing)]
    [InlineData(OrderStatus.Preparing, OrderStatus.Ready)]
    [InlineData(OrderStatus.Ready, OrderStatus.OutForDelivery)]
    [InlineData(OrderStatus.OutForDelivery, OrderStatus.Delivered)]
    public void GetNextStatus_ShouldGoOneStepForward_WhenTheOrderIsForDelivery(OrderStatus current, OrderStatus next)
    {
        OrderStatusRules.GetNextStatus(current, DeliveryType.Delivery).ShouldBe(next);
    }

    [Fact]
    public void GetNextStatus_ShouldSkipOutForDelivery_WhenTheOrderIsForPickup()
    {
        OrderStatusRules.GetNextStatus(OrderStatus.Ready, DeliveryType.Pickup).ShouldBe(OrderStatus.Delivered);
    }

    [Theory]
    [InlineData(OrderStatus.Placed)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Rejected)]
    [InlineData(OrderStatus.Cancelled)]
    public void GetNextStatus_ShouldReturnNull_WhenThereIsNoNextStepForStaff(OrderStatus current)
    {
        OrderStatusRules.GetNextStatus(current, DeliveryType.Delivery).ShouldBeNull();
    }

    [Theory]
    [InlineData(OrderStatus.Delivered, true)]
    [InlineData(OrderStatus.Rejected, true)]
    [InlineData(OrderStatus.Cancelled, true)]
    [InlineData(OrderStatus.Placed, false)]
    [InlineData(OrderStatus.OutForDelivery, false)]
    public void IsFinal_ShouldBeTrueOnlyForDeliveredRejectedAndCancelled(OrderStatus status, bool final)
    {
        OrderStatusRules.IsFinal(status).ShouldBe(final);
    }

    [Theory]
    [InlineData(PaymentMethod.Online, PaymentStatus.Unpaid, true)]
    [InlineData(PaymentMethod.Online, PaymentStatus.Paid, false)]
    [InlineData(PaymentMethod.Cash, PaymentStatus.CashOnDelivery, false)]
    [InlineData(PaymentMethod.Cash, PaymentStatus.Paid, false)]
    public void IsAwaitingOnlinePayment_ShouldBeTrue_OnlyWhenAnOnlineOrderIsNotPaidYet(
        PaymentMethod method,
        PaymentStatus status,
        bool expected)
    {
        OrderStatusRules.IsAwaitingOnlinePayment(method, status).ShouldBe(expected);
    }
}
