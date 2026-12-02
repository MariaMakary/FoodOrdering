using Shared.Contracts.Enums;
using Shared.Contracts.Seed;
using Shouldly;

namespace FoodOrdering.UnitTests.Contracts;

public class DemoOrdersTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 16, 30, 0, DateTimeKind.Utc);
    private static readonly TimeZoneInfo Beirut = TimeZoneInfo.FindSystemTimeZoneById("Asia/Beirut");

    [Fact]
    public void Generate_ShouldReturnTheSameOrders_WhenCalledTwice()
    {
        IReadOnlyList<DemoOrder> first = DemoOrders.Generate(Now, Beirut);
        IReadOnlyList<DemoOrder> second = DemoOrders.Generate(Now, Beirut);

        second.Select(Summary).ShouldBe(first.Select(Summary));
    }

    [Fact]
    public void Generate_ShouldSpreadAbout150OrdersOverTheLastSixWeeks()
    {
        IReadOnlyList<DemoOrder> orders = DemoOrders.Generate(Now, Beirut);

        orders.Count.ShouldBeInRange(130, 170);
        orders.ShouldAllBe(o => o.PlacedAt.Kind == DateTimeKind.Utc);
        orders.ShouldAllBe(o => o.LastStatusChangedAt < Now);
        orders.Min(o => o.PlacedAt).ShouldBeGreaterThan(Now.AddDays(-DemoOrders.Days - 1));
        orders.Select(o => o.PlacedAt).ShouldBeInOrder();
    }

    [Fact]
    public void Generate_ShouldNumberTheOrdersFromTheFirstOrderNumber()
    {
        IReadOnlyList<DemoOrder> orders = DemoOrders.Generate(Now, Beirut);

        orders.Select(o => o.OrderNumber).ShouldBe(
            Enumerable.Range(DemoOrders.FirstOrderNumber, orders.Count).Select(n => $"{DemoOrders.OrderNumberPrefix}{n}"));
        orders.Select(o => o.Id).Distinct().Count().ShouldBe(orders.Count);
    }

    [Fact]
    public void Generate_ShouldBeBusierAtLunchAndDinnerThanInTheAfternoon()
    {
        IReadOnlyList<DemoOrder> orders = DemoOrders.Generate(Now, Beirut);
        int[] localHours = orders.Select(o => TimeZoneInfo.ConvertTimeFromUtc(o.PlacedAt, Beirut).Hour).ToArray();

        localHours.ShouldAllBe(h => h >= 11 && h <= 22);
        localHours.Count(h => h is 12 or 13).ShouldBeGreaterThan(localHours.Count(h => h is 15 or 16) * 2);
        localHours.Count(h => h is 19 or 20).ShouldBeGreaterThan(localHours.Count(h => h is 15 or 16) * 2);
    }

    [Fact]
    public void Generate_ShouldMakeMostOrdersDeliveredAndSomeCancelledOrRejected()
    {
        IReadOnlyList<DemoOrder> orders = DemoOrders.Generate(Now, Beirut);

        orders.Count(o => o.Status == OrderStatus.Delivered).ShouldBeGreaterThan(orders.Count * 3 / 4);
        orders.ShouldContain(o => o.Status == OrderStatus.Cancelled);
        orders.ShouldContain(o => o.Status == OrderStatus.Rejected);
        orders.ShouldAllBe(o => o.Status == OrderStatus.Delivered || o.Status == OrderStatus.Cancelled || o.Status == OrderStatus.Rejected);
    }

    [Fact]
    public void Generate_ShouldFollowTheOrderStatusRules()
    {
        foreach (DemoOrder order in DemoOrders.Generate(Now, Beirut))
        {
            OrderStatus[] steps = order.History.Select(h => h.Status).ToArray();
            order.History.Select(h => h.ChangedAt).ShouldBeInOrder();
            steps[0].ShouldBe(OrderStatus.Placed);
            steps[^1].ShouldBe(order.Status);

            OrderStatus[] expected = order.Status switch
            {
                OrderStatus.Cancelled => [OrderStatus.Placed, OrderStatus.Cancelled],
                OrderStatus.Rejected => [OrderStatus.Placed, OrderStatus.Rejected],
                _ when order.DeliveryType == DeliveryType.Delivery =>
                [
                    OrderStatus.Placed, OrderStatus.Accepted, OrderStatus.Preparing,
                    OrderStatus.Ready, OrderStatus.OutForDelivery, OrderStatus.Delivered
                ],
                _ => [OrderStatus.Placed, OrderStatus.Accepted, OrderStatus.Preparing, OrderStatus.Ready, OrderStatus.Delivered]
            };
            steps.ShouldBe(expected);
        }
    }

    [Fact]
    public void Generate_ShouldPayOnlineOrdersBeforeTheyAreAccepted()
    {
        foreach (DemoOrder order in DemoOrders.Generate(Now, Beirut))
        {
            bool paidOnline = order.PaymentMethod == PaymentMethod.Online && order.Status == OrderStatus.Delivered;
            (order.Payment is not null).ShouldBe(paidOnline);
            if (order.Payment is not null)
            {
                order.Payment.PaidAt.ShouldBeLessThan(order.History.Single(h => h.Status == OrderStatus.Accepted).ChangedAt);
            }
        }
    }

    [Fact]
    public void Generate_ShouldRateOnlyDeliveredDishesOncePerOrder()
    {
        IReadOnlyList<DemoOrder> orders = DemoOrders.Generate(Now, Beirut);

        orders.SelectMany(o => o.Ratings).ShouldNotBeEmpty();
        foreach (DemoOrder order in orders.Where(o => o.Ratings.Count > 0))
        {
            order.Status.ShouldBe(OrderStatus.Delivered);
            order.Ratings.Select(r => r.MenuItemId).ShouldBeUnique();
            order.Ratings.ShouldAllBe(r => order.Items.Any(i => i.Dish.Id == r.MenuItemId));
            order.Ratings.ShouldAllBe(r => r.Stars >= 1 && r.Stars <= 5 && r.RatedAt == order.LastStatusChangedAt + DemoOrders.RatingDelay);
        }
    }

    [Fact]
    public void Generate_ShouldGiveDeliveryOrdersTheCustomerAddress()
    {
        foreach (DemoOrder order in DemoOrders.Generate(Now, Beirut))
        {
            order.Address.ShouldBe(order.DeliveryType == DeliveryType.Delivery ? order.Customer.Address : null);
            order.Total.ShouldBe(order.Items.Sum(i => (i.Dish.Price + i.Extras.Sum(e => e.Price)) * i.Quantity));
        }
    }

    private static string Summary(DemoOrder order) =>
        $"{order.Id}|{order.OrderNumber}|{order.Customer.Id}|{order.Status}|{order.Total}|{order.PlacedAt:O}|{order.Ratings.Count}";
}
