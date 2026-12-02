using Admin.Web.Models.Entities;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class OrderDetailsMappingTests
{
    [Theory]
    [InlineData(PaymentMethod.Cash, PaymentStatus.CashOnDelivery, false)]
    [InlineData(PaymentMethod.Online, PaymentStatus.Paid, true)]
    [InlineData(PaymentMethod.Online, PaymentStatus.Unpaid, false)]
    public void ToRow_ShouldCopyThePaymentMethodAndWhetherItIsPaid(PaymentMethod method, PaymentStatus status, bool isPaid)
    {
        var order = new Order
        {
            Id = Guid.NewGuid(),
            OrderNumber = "FO-1046",
            CustomerName = "Sara Haddad",
            PlacedAt = new DateTime(2026, 12, 2, 18, 33, 0, DateTimeKind.Utc),
            Total = 27m,
            PaymentMethod = method,
            PaymentStatus = status,
            Status = OrderStatus.Delivered
        };

        OrderHistoryRowViewModel row = OrderDetailsMapping.ToRow(order);

        row.PaymentMethod.ShouldBe(method);
        row.IsPaid.ShouldBe(isPaid);
        row.OrderNumber.ShouldBe("FO-1046");
        row.Status.ShouldBe(OrderStatus.Delivered);
    }
}
