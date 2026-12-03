using Client.Web.Models.ViewModels;
using Client.Web.Services;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Client.Services;

public class OrderTimelineTests
{
    [Fact]
    public void Build_ShouldSkipOutForDelivery_WhenTheOrderIsPickup()
    {
        IReadOnlyList<OrderTimelineStep> steps = OrderTimeline.Build(OrderStatus.Preparing, DeliveryType.Pickup, []);

        steps.Select(s => s.Status).ShouldNotContain(OrderStatus.OutForDelivery);
        steps.Select(s => s.State).ShouldBe(
        [
            OrderTimeline.Done, OrderTimeline.Done, OrderTimeline.Current, OrderTimeline.Pending, OrderTimeline.Pending
        ]);
    }

    [Fact]
    public void Build_ShouldShowOutForDelivery_WhenTheOrderIsDelivery()
    {
        IReadOnlyList<OrderTimelineStep> steps = OrderTimeline.Build(OrderStatus.Placed, DeliveryType.Delivery, []);

        steps.Count.ShouldBe(6);
        steps.ShouldContain(s => s.Status == OrderStatus.OutForDelivery);
    }

    [Theory]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Rejected)]
    public void Build_ShouldEndAtTheStop_WhenTheOrderWasStopped(OrderStatus status)
    {
        IReadOnlyList<OrderTimelineStep> steps = OrderTimeline.Build(status, DeliveryType.Delivery, []);

        steps.Select(s => s.Status).ShouldBe([OrderStatus.Placed, status]);
        steps[1].IsStopped.ShouldBeTrue();
        steps[1].IsCurrent.ShouldBeTrue();
    }

    [Fact]
    public void Build_ShouldMarkEveryStepDone_WhenTheOrderWasDelivered()
    {
        IReadOnlyList<OrderTimelineStep> steps = OrderTimeline.Build(OrderStatus.Delivered, DeliveryType.Pickup, []);

        steps.ShouldAllBe(s => s.State == OrderTimeline.Done);
    }

    [Fact]
    public void Build_ShouldUseTheLatestTime_WhenAStepWasReachedTwice()
    {
        var first = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var latest = first.AddMinutes(5);

        IReadOnlyList<OrderTimelineStep> steps = OrderTimeline.Build(OrderStatus.Accepted, DeliveryType.Pickup,
        [
            new OrderStatusHistoryViewModel { Status = OrderStatus.Placed, ChangedAt = first },
            new OrderStatusHistoryViewModel { Status = OrderStatus.Placed, ChangedAt = latest }
        ]);

        steps[0].ReachedAt.ShouldBe(latest);
        steps[1].ReachedAt.ShouldBeNull();
    }
}
