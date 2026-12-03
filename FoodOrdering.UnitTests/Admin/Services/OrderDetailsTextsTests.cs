using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class OrderDetailsTextsTests
{
    private static readonly TimeZoneInfo Beirut = TimeZoneInfo.FindSystemTimeZoneById("Asia/Beirut");
    private static readonly DateTime Now = new(2026, 12, 2, 18, 42, 0, DateTimeKind.Utc);

    [Fact]
    public void LocalTime_ShouldShowOnlyTheTime_WhenItIsTodayInTheRestaurant()
    {
        OrderDetailsTexts.LocalTime(new DateTime(2026, 12, 2, 18, 33, 0, DateTimeKind.Utc), Beirut, Now).ShouldBe("20:33");
    }

    [Fact]
    public void LocalTime_ShouldAddTheDate_WhenItIsAnotherDayInTheRestaurant()
    {
        OrderDetailsTexts.LocalTime(new DateTime(2026, 11, 28, 10, 5, 0, DateTimeKind.Utc), Beirut, Now).ShouldBe("28 Nov 12:05");
    }

    [Fact]
    public void LocalTime_ShouldAddTheYear_WhenItIsAnotherYear()
    {
        OrderDetailsTexts.LocalTime(new DateTime(2025, 12, 30, 10, 5, 0, DateTimeKind.Utc), Beirut, Now).ShouldBe("30 Dec 2025 12:05");
    }

    [Fact]
    public void LocalTime_ShouldUseTheRestaurantDay_WhenUtcIsStillYesterday()
    {
        DateTime now = new(2026, 12, 2, 23, 30, 0, DateTimeKind.Utc);

        OrderDetailsTexts.LocalTime(new DateTime(2026, 12, 2, 22, 10, 0, DateTimeKind.Utc), Beirut, now).ShouldBe("00:10");
    }

    [Theory]
    [InlineData(0, "just now")]
    [InlineData(1, "1 minute ago")]
    [InlineData(9, "9 minutes ago")]
    [InlineData(60, "1 hour ago")]
    [InlineData(150, "2 hours ago")]
    [InlineData(1440, "1 day ago")]
    [InlineData(4320, "3 days ago")]
    public void Ago_ShouldSayHowLongAgo(int minutes, string expected)
    {
        OrderDetailsTexts.Ago(Now.AddMinutes(-minutes), Now).ShouldBe(expected);
    }

    [Fact]
    public void PlacedLine_ShouldJoinTimeTypeCustomerAndAge()
    {
        var order = new AdminOrderDetailsViewModel
        {
            PlacedAt = Now.AddMinutes(-9),
            DeliveryType = DeliveryType.Delivery,
            CustomerName = "Sara Haddad"
        };

        OrderDetailsTexts.PlacedLine(order, Beirut, Now).ShouldBe("Placed 20:33 · Delivery · Sara Haddad · 9 minutes ago");
    }

    [Fact]
    public void Payment_ShouldShowTheAmountAndTime_WhenAnOnlineOrderIsPaid()
    {
        var order = new AdminOrderDetailsViewModel
        {
            PaymentMethod = PaymentMethod.Online,
            PaymentStatus = PaymentStatus.Paid,
            PaidAmount = 27m,
            PaidAt = Now.AddMinutes(-8)
        };

        OrderDetailsTexts.Payment(order, Beirut, Now).ShouldBe(new OrderPaymentSummary("Online", "Paid $27.00 at 20:34", "Paid"));
    }

    [Fact]
    public void Payment_ShouldSayTheOrderNeedsARefund_WhenAPaidOrderWasCancelled()
    {
        var order = new AdminOrderDetailsViewModel
        {
            Status = OrderStatus.Cancelled,
            PaymentMethod = PaymentMethod.Online,
            PaymentStatus = PaymentStatus.Paid,
            PaidAmount = 27m,
            PaidAt = Now.AddMinutes(-8)
        };

        OrderDetailsTexts.Payment(order, Beirut, Now)
            .ShouldBe(new OrderPaymentSummary("Online", "Paid $27.00 at 20:34 · needs refund", PayStates.Refund));
    }

    [Fact]
    public void Payment_ShouldSayAwaitingPayment_WhenAnOnlineOrderIsNotPaid()
    {
        var order = new AdminOrderDetailsViewModel { PaymentMethod = PaymentMethod.Online, PaymentStatus = PaymentStatus.Unpaid };

        OrderDetailsTexts.Payment(order, Beirut, Now).ShouldBe(new OrderPaymentSummary("Online", "Awaiting payment", "Awaiting"));
    }

    [Theory]
    [InlineData(DeliveryType.Delivery, "Pay on delivery")]
    [InlineData(DeliveryType.Pickup, "Pay on pickup")]
    public void Payment_ShouldSayWhenTheCustomerPays_WhenACashOrderIsNotPaidYet(DeliveryType deliveryType, string expected)
    {
        var order = new AdminOrderDetailsViewModel
        {
            DeliveryType = deliveryType,
            PaymentMethod = PaymentMethod.Cash,
            PaymentStatus = PaymentStatus.CashOnDelivery
        };

        OrderDetailsTexts.Payment(order, Beirut, Now).ShouldBe(new OrderPaymentSummary("Cash", expected, "Cash"));
    }

    [Fact]
    public void Payment_ShouldSayPaid_WhenACashOrderIsPaidWithoutAPaymentRow()
    {
        var order = new AdminOrderDetailsViewModel { PaymentMethod = PaymentMethod.Cash, PaymentStatus = PaymentStatus.Paid };

        OrderDetailsTexts.Payment(order, Beirut, Now).ShouldBe(new OrderPaymentSummary("Cash", "Paid", "Paid"));
    }

    [Theory]
    [InlineData("Rana Khoury", true)]
    [InlineData(OrderDetailsMapping.CustomerName, false)]
    [InlineData(OrderDetailsMapping.DeletedUserName, false)]
    public void IsStaffName_ShouldBeFalseOnlyForTheCustomerAndDeletedUsers(string changedBy, bool expected)
    {
        OrderDetailsTexts.IsStaffName(changedBy).ShouldBe(expected);
    }
}
