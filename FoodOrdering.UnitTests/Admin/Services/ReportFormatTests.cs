using Admin.Web.Services;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class ReportFormatTests
{
    [Fact]
    public void Money_ShouldShowDollarsWithThousandsAndTwoDecimals()
    {
        ReportFormat.Money(12345.5m).ShouldBe("$12,345.50");
    }

    [Fact]
    public void Minutes_ShouldShowADash_WhenThereIsNoValue()
    {
        ReportFormat.Minutes(null).ShouldBe("-");
        ReportFormat.Minutes(12.34).ShouldBe("12.3 min");
    }

    [Fact]
    public void Percent_ShouldTurnARateIntoAPercentage()
    {
        ReportFormat.Percent(0.125).ShouldBe("12.5%");
    }

    [Fact]
    public void DayCount_ShouldCountBothEnds()
    {
        ReportFormat.DayCount(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)).ShouldBe("30 days");
        ReportFormat.DayCount(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 1)).ShouldBe("1 day");
    }
}
