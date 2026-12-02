using Shared.Contracts.Formatting;
using Shouldly;

namespace FoodOrdering.UnitTests.Contracts;

public class RestaurantTimeTests
{
    private static readonly RestaurantTime Beirut = RestaurantTime.FromId("Asia/Beirut");

    [Fact]
    public void DateAndTime_ShouldShowLebanonTime_WhenGivenAUtcTimeInWinter()
    {
        Beirut.DateAndTime(new DateTime(2026, 12, 2, 21, 15, 0, DateTimeKind.Utc)).ShouldBe("2 Dec 2026, 23:15");
    }

    [Fact]
    public void DateAndTime_ShouldShowLebanonSummerTime_WhenGivenAUtcTimeInSummer()
    {
        Beirut.DateAndTime(new DateTime(2026, 7, 1, 9, 0, 0, DateTimeKind.Utc)).ShouldBe("1 Jul 2026, 12:00");
    }

    [Fact]
    public void Date_ShouldMoveToTheNextDay_WhenTheUtcTimeIsAfterLebanonMidnight()
    {
        Beirut.Date(new DateTime(2026, 12, 2, 22, 30, 0, DateTimeKind.Utc)).ShouldBe("3 Dec 2026");
    }

    [Fact]
    public void Time_ShouldUseTheTwentyFourHourClock_WhenGivenAnAfternoonTime()
    {
        Beirut.Time(new DateTime(2026, 12, 2, 13, 5, 0, DateTimeKind.Utc)).ShouldBe("15:05");
    }

    [Fact]
    public void ToLocal_ShouldTreatTheTimeAsUtc_WhenItsKindIsUnspecified()
    {
        Beirut.ToLocal(new DateTime(2026, 12, 2, 10, 0, 0, DateTimeKind.Unspecified)).Hour.ShouldBe(12);
    }

    [Fact]
    public void Iso_ShouldMarkTheTimeAsUtc_WhenItsKindIsUnspecified()
    {
        RestaurantTime.Iso(new DateTime(2026, 12, 2, 10, 0, 0, DateTimeKind.Unspecified)).ShouldBe("2026-12-02T10:00:00.0000000Z");
    }
}
