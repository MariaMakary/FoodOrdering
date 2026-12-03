using Admin.Web.Services;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class PayStatesTests
{
    [Theory]
    [InlineData(true, PaymentMethod.Online, OrderStatus.Placed, PayStates.Paid)]
    [InlineData(true, PaymentMethod.Cash, OrderStatus.Delivered, PayStates.Paid)]
    [InlineData(false, PaymentMethod.Cash, OrderStatus.Preparing, PayStates.Cash)]
    [InlineData(false, PaymentMethod.Online, OrderStatus.Placed, PayStates.Awaiting)]
    [InlineData(false, PaymentMethod.Online, OrderStatus.Cancelled, PayStates.Awaiting)]
    [InlineData(true, PaymentMethod.Online, OrderStatus.Cancelled, PayStates.Refund)]
    [InlineData(true, PaymentMethod.Online, OrderStatus.Rejected, PayStates.Refund)]
    public void Of_ShouldShowHowTheOrderIsPaid_WhenGivenItsPaymentAndStatus(
        bool isPaid, PaymentMethod method, OrderStatus status, string expected)
    {
        PayStates.Of(isPaid, method, status).ShouldBe(expected);
    }

    [Theory]
    [InlineData(PayStates.Paid, "Paid")]
    [InlineData(PayStates.Cash, "Cash")]
    [InlineData(PayStates.Awaiting, "Awaiting payment")]
    [InlineData(PayStates.Refund, "Needs refund")]
    public void LabelOf_ShouldGiveTheTextShownToStaff_WhenGivenAPayState(string payState, string expected)
    {
        PayStates.LabelOf(payState).ShouldBe(expected);
    }
}
