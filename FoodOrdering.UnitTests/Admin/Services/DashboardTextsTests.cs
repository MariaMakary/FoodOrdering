using Admin.Web.Services;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class DashboardTextsTests
{
    [Theory]
    [InlineData(5, "morning")]
    [InlineData(11, "morning")]
    [InlineData(12, "afternoon")]
    [InlineData(17, "afternoon")]
    [InlineData(18, "evening")]
    [InlineData(23, "evening")]
    [InlineData(0, "evening")]
    [InlineData(4, "evening")]
    public void PartOfDayOf_ShouldMatchTheLocalHour(int localHour, string expected)
    {
        DashboardTexts.PartOfDayOf(localHour).ShouldBe(expected);
    }

    [Fact]
    public void GreetingFor_ShouldAddTheFirstName()
    {
        DashboardTexts.GreetingFor(9, "Rana").ShouldBe("Good morning, Rana");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GreetingFor_ShouldLeaveOutTheName_WhenTheUserHasNoFirstName(string? firstName)
    {
        DashboardTexts.GreetingFor(20, firstName).ShouldBe("Good evening");
    }

    [Theory]
    [InlineData("Asia/Beirut", "Beirut")]
    [InlineData("America/New_York", "New York")]
    [InlineData("America/Argentina/Buenos_Aires", "Buenos Aires")]
    [InlineData("UTC", "UTC")]
    public void PlaceOf_ShouldReturnTheCityOfTheTimeZone(string timeZoneId, string expected)
    {
        DashboardTexts.PlaceOf(timeZoneId).ShouldBe(expected);
    }

    [Fact]
    public void DateLineOf_ShouldShowTheWeekdayDayMonthAndPlace()
    {
        DashboardTexts.DateLineOf(new DateOnly(2026, 12, 2), "Beirut").ShouldBe("Wednesday 2 December · Beirut");
    }

    [Theory]
    [InlineData(0, DashboardTexts.CaughtUpText)]
    [InlineData(1, DashboardTexts.PendingOneText)]
    [InlineData(2, DashboardTexts.PendingManyText)]
    [InlineData(14, DashboardTexts.PendingManyText)]
    public void PendingTextOf_ShouldMatchTheNumberOfWaitingOrders(int count, string expected)
    {
        DashboardTexts.PendingTextOf(count).ShouldBe(expected);
    }
}
