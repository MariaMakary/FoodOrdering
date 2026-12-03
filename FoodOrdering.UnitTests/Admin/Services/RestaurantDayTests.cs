using Admin.Web.Services;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class RestaurantDayTests
{
    private static readonly TimeZoneInfo Beirut = TimeZoneInfo.FindSystemTimeZoneById("Asia/Beirut");

    [Fact]
    public void Today_ShouldUseTheRestaurantsLocalDay_WhenItIsAlreadyTomorrowThere()
    {
        var time = new FixedTimeProvider(new DateTimeOffset(2026, 11, 29, 23, 30, 0, TimeSpan.Zero));

        RestaurantDay today = RestaurantDay.Today(time, Beirut);

        today.Date.ShouldBe(new DateOnly(2026, 11, 30));
        today.StartUtc.ShouldBe(new DateTime(2026, 11, 29, 22, 0, 0, DateTimeKind.Utc));
        today.EndUtc.ShouldBe(new DateTime(2026, 11, 30, 22, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Today_ShouldBeTheUtcDay_WhenTheRestaurantIsInUtc()
    {
        var time = new FixedTimeProvider(new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero));

        RestaurantDay today = RestaurantDay.Today(time, TimeZoneInfo.Utc);

        today.StartUtc.ShouldBe(new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc));
        today.EndUtc.ShouldBe(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Today_ShouldNotFail_OnTheDayTheClocksSkipMidnight()
    {
        var time = new FixedTimeProvider(new DateTimeOffset(2026, 3, 29, 10, 0, 0, TimeSpan.Zero));

        RestaurantDay today = Should.NotThrow(() => RestaurantDay.Today(time, Beirut));

        today.Date.ShouldBe(new DateOnly(2026, 3, 29));
        today.StartUtc.ShouldBeLessThan(today.EndUtc);
        (today.EndUtc - today.StartUtc).ShouldBeLessThanOrEqualTo(TimeSpan.FromHours(24));
    }

    [Theory]
    [InlineData(1, 1, 1, 2000, 1, 1)]
    [InlineData(9999, 12, 31, 2999, 12, 31)]
    [InlineData(2026, 12, 2, 2026, 12, 2)]
    public void Clamp_ShouldKeepTheDayInTheSupportedRange_WhenGivenAnyDay(int y, int m, int d, int ey, int em, int ed)
    {
        RestaurantDay.Clamp(new DateOnly(y, m, d)).ShouldBe(new DateOnly(ey, em, ed));
        Should.NotThrow(() => RestaurantDay.StartOfDayUtc(RestaurantDay.Clamp(new DateOnly(y, m, d)).AddDays(1), Beirut));
    }
}

public sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}
