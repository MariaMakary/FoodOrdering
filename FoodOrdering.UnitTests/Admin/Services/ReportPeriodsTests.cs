using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class ReportPeriodsTests
{
    private static readonly DateOnly Today = new(2026, 12, 2);

    [Fact]
    public void For_ShouldOfferTheLast7And30DaysAndThisMonthEndingToday()
    {
        IReadOnlyList<ReportPeriodViewModel> periods = ReportPeriods.For(Today, Today, Today);

        periods.Select(p => p.Label).ShouldBe([ReportPeriods.Last7Days, ReportPeriods.Last30Days, ReportPeriods.ThisMonth]);
        periods[0].From.ShouldBe(new DateOnly(2026, 11, 26));
        periods[1].From.ShouldBe(new DateOnly(2026, 11, 3));
        periods[2].From.ShouldBe(new DateOnly(2026, 12, 1));
        periods.ShouldAllBe(p => p.To == Today);
    }

    [Fact]
    public void For_ShouldMarkThePeriodThatMatchesTheShownRange()
    {
        IReadOnlyList<ReportPeriodViewModel> periods = ReportPeriods.For(Today, new DateOnly(2026, 11, 3), Today);

        periods.Single(p => p.IsSelected).Label.ShouldBe(ReportPeriods.Last30Days);
    }

    [Fact]
    public void For_ShouldMarkNoPeriod_WhenTheRangeIsCustom()
    {
        IReadOnlyList<ReportPeriodViewModel> periods = ReportPeriods.For(Today, new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 15));

        periods.ShouldAllBe(p => !p.IsSelected);
    }

    [Fact]
    public void For_ShouldMakeThisMonthOneDay_WhenTodayIsTheFirst()
    {
        var first = new DateOnly(2026, 12, 1);

        ReportPeriodViewModel thisMonth = ReportPeriods.For(first, first, first).Single(p => p.Label == ReportPeriods.ThisMonth);

        thisMonth.From.ShouldBe(first);
        thisMonth.To.ShouldBe(first);
    }
}
