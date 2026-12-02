using Client.Web.Services;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Client.Services;

public class PaymentStatusTextsTests
{
    public static TheoryData<PaymentStatus, DeliveryType, OrderStatus> EveryCombination()
    {
        var data = new TheoryData<PaymentStatus, DeliveryType, OrderStatus>();
        foreach (PaymentStatus status in Enum.GetValues<PaymentStatus>())
        {
            foreach (DeliveryType deliveryType in Enum.GetValues<DeliveryType>())
            {
                foreach (OrderStatus orderStatus in Enum.GetValues<OrderStatus>())
                {
                    data.Add(status, deliveryType, orderStatus);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EveryCombination))]
    public void LabelOf_ShouldGiveEveryPaymentStatusALabelAndABadgeClass(PaymentStatus status, DeliveryType deliveryType, OrderStatus orderStatus)
    {
        PaymentStatusTexts.LabelOf(status, deliveryType, orderStatus).ShouldNotBeNullOrWhiteSpace();
        PaymentStatusTexts.BadgeClassOf(status, orderStatus).ShouldStartWith("pay-badge--");
    }

    [Theory]
    [InlineData(PaymentStatus.Paid, DeliveryType.Delivery, OrderStatus.Delivered, "Paid", PaymentStatusTexts.PaidClass)]
    [InlineData(PaymentStatus.Paid, DeliveryType.Pickup, OrderStatus.Placed, "Paid", PaymentStatusTexts.PaidClass)]
    [InlineData(PaymentStatus.CashOnDelivery, DeliveryType.Delivery, OrderStatus.Placed, "Cash on delivery", PaymentStatusTexts.CashClass)]
    [InlineData(PaymentStatus.CashOnDelivery, DeliveryType.Pickup, OrderStatus.Ready, "Pay at the counter", PaymentStatusTexts.CashClass)]
    [InlineData(PaymentStatus.Unpaid, DeliveryType.Delivery, OrderStatus.Placed, "Waiting for payment", PaymentStatusTexts.WaitingClass)]
    [InlineData(PaymentStatus.Unpaid, DeliveryType.Pickup, OrderStatus.Placed, "Waiting for payment", PaymentStatusTexts.WaitingClass)]
    public void LabelOf_ShouldReturnTheBadgeText(
        PaymentStatus status,
        DeliveryType deliveryType,
        OrderStatus orderStatus,
        string label,
        string badgeClass)
    {
        PaymentStatusTexts.LabelOf(status, deliveryType, orderStatus).ShouldBe(label);
        PaymentStatusTexts.BadgeClassOf(status, orderStatus).ShouldBe(badgeClass);
    }

    [Fact]
    public void LabelOf_ShouldSayDifferentThingsForCash_WhenTheOrderIsPickupOrDelivery()
    {
        PaymentStatusTexts.LabelOf(PaymentStatus.CashOnDelivery, DeliveryType.Pickup, OrderStatus.Placed)
            .ShouldNotBe(PaymentStatusTexts.LabelOf(PaymentStatus.CashOnDelivery, DeliveryType.Delivery, OrderStatus.Placed));
    }

    [Theory]
    [InlineData(PaymentStatus.Unpaid, OrderStatus.Cancelled, "Not paid")]
    [InlineData(PaymentStatus.Unpaid, OrderStatus.Rejected, "Not paid")]
    [InlineData(PaymentStatus.CashOnDelivery, OrderStatus.Cancelled, "Not charged")]
    [InlineData(PaymentStatus.CashOnDelivery, OrderStatus.Rejected, "Not charged")]
    public void LabelOf_ShouldNotAskForPayment_WhenTheOrderWasCancelledOrRejected(PaymentStatus status, OrderStatus orderStatus, string label)
    {
        PaymentStatusTexts.LabelOf(status, DeliveryType.Delivery, orderStatus).ShouldBe(label);
        PaymentStatusTexts.BadgeClassOf(status, orderStatus).ShouldBe(PaymentStatusTexts.ClosedClass);
    }
}
