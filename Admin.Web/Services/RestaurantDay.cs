namespace Admin.Web.Services;

public sealed record RestaurantDay(DateOnly Date, DateTime StartUtc, DateTime EndUtc)
{
    public static RestaurantDay Today(TimeProvider time, TimeZoneInfo zone)
    {
        DateTime localNow = TimeZoneInfo.ConvertTimeFromUtc(time.GetUtcNow().UtcDateTime, zone);
        DateOnly date = DateOnly.FromDateTime(localNow);

        return new RestaurantDay(date, StartOfDayUtc(date, zone), StartOfDayUtc(date.AddDays(1), zone));
    }

    public static DateOnly LocalDateOf(DateTime utc, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, zone));

    public static int LocalHourOf(DateTime utc, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTimeFromUtc(utc, zone).Hour;

    public static DateTime StartOfDayUtc(DateOnly date, TimeZoneInfo zone)
    {
        DateTime localStart = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(localStart))
        {
            localStart = localStart.AddMinutes(30);
        }

        return TimeZoneInfo.ConvertTimeToUtc(localStart, zone);
    }
}
