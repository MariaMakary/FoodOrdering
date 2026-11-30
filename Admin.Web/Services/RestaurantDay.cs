namespace Admin.Web.Services;

public sealed record RestaurantDay(DateOnly Date, DateTime StartUtc, DateTime EndUtc)
{
    public static RestaurantDay Today(TimeProvider time, TimeZoneInfo zone)
    {
        DateTime localNow = TimeZoneInfo.ConvertTimeFromUtc(time.GetUtcNow().UtcDateTime, zone);
        DateOnly date = DateOnly.FromDateTime(localNow);

        return new RestaurantDay(date, ToUtc(date, zone), ToUtc(date.AddDays(1), zone));
    }

    private static DateTime ToUtc(DateOnly date, TimeZoneInfo zone)
    {
        DateTime localStart = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(localStart))
        {
            localStart = localStart.AddMinutes(30);
        }

        return TimeZoneInfo.ConvertTimeToUtc(localStart, zone);
    }
}
