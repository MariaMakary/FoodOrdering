using Admin.Web.Services;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class OrderCardsAgeTests
{
    private static readonly DateTime PlacedAt = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Unspecified);

    [Fact]
    public void MinutesWaiting_ShouldCountWholeMinutes_WhenTimeHasPassed()
    {
        OrderCards.MinutesWaiting(PlacedAt, new DateTimeOffset(2026, 12, 1, 10, 7, 59, TimeSpan.Zero)).ShouldBe(7);
    }

    [Fact]
    public void MinutesWaiting_ShouldBeZero_WhenTheClockIsBehind()
    {
        OrderCards.MinutesWaiting(PlacedAt, new DateTimeOffset(2026, 12, 1, 9, 58, 0, TimeSpan.Zero)).ShouldBe(0);
    }

    [Theory]
    [InlineData(OrderStatus.Placed, 4, false)]
    [InlineData(OrderStatus.Placed, 5, true)]
    [InlineData(OrderStatus.Preparing, 24, false)]
    [InlineData(OrderStatus.Delivered, 600, false)]
    public void IsLate_ShouldFollowTheLimitForTheStatus_WhenGivenMinutes(OrderStatus status, int minutes, bool expected)
    {
        OrderCards.IsLate(status, minutes).ShouldBe(expected);
    }
}
