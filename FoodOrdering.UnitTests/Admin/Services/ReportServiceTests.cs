using Admin.Web.Options;
using Admin.Web.Repositories;
using Admin.Web.Services;
using NSubstitute;
using Shouldly;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace FoodOrdering.UnitTests.Admin.Services;

public class ReportServiceTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    [Fact]
    public void Range_ShouldBeTheLast30DaysIncludingToday_WhenNothingIsGiven()
    {
        (DateOnly from, DateOnly to) = ReportService.Range(null, null, Today);

        from.ShouldBe(new DateOnly(2026, 11, 1));
        to.ShouldBe(Today);
    }

    [Fact]
    public void Range_ShouldEndAtTheGivenDay_WhenOnlyToIsGiven()
    {
        (DateOnly from, DateOnly to) = ReportService.Range(null, new DateOnly(2026, 10, 31), Today);

        from.ShouldBe(new DateOnly(2026, 10, 2));
        to.ShouldBe(new DateOnly(2026, 10, 31));
    }

    [Fact]
    public void Range_ShouldSwapTheDays_WhenTheyAreReversed()
    {
        (DateOnly from, DateOnly to) = ReportService.Range(new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 10), Today);

        from.ShouldBe(new DateOnly(2026, 11, 10));
        to.ShouldBe(new DateOnly(2026, 11, 20));
    }

    [Fact]
    public void Range_ShouldKeepAtMostOneYear_WhenTheRangeIsLonger()
    {
        (DateOnly from, DateOnly to) = ReportService.Range(new DateOnly(2020, 1, 1), Today, Today);

        to.ShouldBe(Today);
        (to.DayNumber - from.DayNumber + 1).ShouldBe(ReportService.MaxDays);
    }

    [Fact]
    public void GetRestaurantNow_ShouldBeTheRestaurantsLocalTime_WhenUtcIsStillTheDayBefore()
    {
        var service = new ReportService(
            Substitute.For<IReportRepository>(),
            MsOptions.Create(new RestaurantOptions { TimeZone = "Asia/Beirut" }),
            new FixedTimeProvider(new DateTimeOffset(2026, 11, 30, 23, 30, 0, TimeSpan.Zero)));

        service.GetRestaurantNow().ShouldBe(new DateTime(2026, 12, 1, 1, 30, 0));
    }
}
