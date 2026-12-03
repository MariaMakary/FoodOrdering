using Admin.Web.Models.Dtos;
using Admin.Web.Models.ViewModels;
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
    public void Range_ShouldStayWithinSupportedDays_WhenTheDaysAreFarAway()
    {
        (DateOnly from, DateOnly to) = ReportService.Range(DateOnly.MinValue, DateOnly.MaxValue, Today);

        to.ShouldBe(RestaurantDay.Latest);
        from.ShouldBeGreaterThanOrEqualTo(RestaurantDay.Earliest);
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

    [Fact]
    public void PageFor_ShouldShowTheRangeAndMarkTheMatchingPeriod_WhenItIsTheLast7Days()
    {
        var summary = new ReportSummaryDto { TotalOrders = 7 };
        var data = new ReportDataDto { From = new DateOnly(2026, 11, 26), To = new DateOnly(2026, 12, 2), Summary = summary };

        ReportsViewModel page = ReportService.PageFor(data, new DateOnly(2026, 12, 2));

        page.From.ShouldBe(data.From);
        page.To.ShouldBe(data.To);
        page.Summary.ShouldBeSameAs(summary);
        page.Periods.Count.ShouldBe(3);
        page.Periods.Single(p => p.IsSelected).Label.ShouldBe(ReportPeriods.Last7Days);
    }

    [Fact]
    public void PageFor_ShouldMarkNoPeriod_WhenTheRangeIsCustom()
    {
        var data = new ReportDataDto { From = new DateOnly(2026, 10, 5), To = new DateOnly(2026, 10, 9) };

        ReportService.PageFor(data, new DateOnly(2026, 12, 2)).Periods.ShouldAllBe(p => !p.IsSelected);
    }
}
