using System.Globalization;

namespace Shared.Contracts.Formatting;

public sealed class RestaurantTime(TimeZoneInfo zone)
{
    public const string DateTimeFormat = "d MMM yyyy, HH:mm";
    public const string DateFormat = "d MMM yyyy";
    public const string TimeFormat = "HH:mm";

    public TimeZoneInfo Zone { get; } = zone;

    public static RestaurantTime FromId(string timeZoneId) =>
        new(TimeZoneInfo.FindSystemTimeZoneById(timeZoneId));

    public DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);

    public string DateAndTime(DateTime utc) => Format(utc, DateTimeFormat);

    public string Date(DateTime utc) => Format(utc, DateFormat);

    public string Time(DateTime utc) => Format(utc, TimeFormat);

    public static string Iso(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);

    private string Format(DateTime utc, string format) =>
        ToLocal(utc).ToString(format, CultureInfo.InvariantCulture);
}
