using Admin.Web.Models.Entities;
using Admin.Web.Services;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class RevenueTests
{
    [Theory]
    [InlineData(PaymentStatus.Paid, OrderStatus.Delivered, true)]
    [InlineData(PaymentStatus.Paid, OrderStatus.Preparing, true)]
    [InlineData(PaymentStatus.Paid, OrderStatus.Cancelled, false)]
    [InlineData(PaymentStatus.Paid, OrderStatus.Rejected, false)]
    [InlineData(PaymentStatus.Unpaid, OrderStatus.Placed, false)]
    [InlineData(PaymentStatus.CashOnDelivery, OrderStatus.OutForDelivery, false)]
    public void Counts_ShouldCountOnlyMoneyTakenAndKept_WhenGivenAnOrdersPaymentAndStatus(
        PaymentStatus paymentStatus, OrderStatus status, bool expected)
    {
        Revenue.Counts(paymentStatus, status).ShouldBe(expected);
        Revenue.CountsOrder.Compile()(new Order { PaymentStatus = paymentStatus, Status = status }).ShouldBe(expected);
    }
}
