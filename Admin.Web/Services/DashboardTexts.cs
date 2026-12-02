using System.Globalization;

namespace Admin.Web.Services;

public static class DashboardTexts
{
    public const string PendingOneText = "order needs a yes or no";
    public const string PendingManyText = "orders need a yes or no";
    public const string CaughtUpText = "All caught up. New orders appear here the moment they arrive.";

    public static string PartOfDayOf(int localHour) => localHour switch
    {
        >= 5 and < 12 => "morning",
        >= 12 and < 18 => "afternoon",
        _ => "evening"
    };

    public static string GreetingFor(int localHour, string? firstName)
    {
        string greeting = $"Good {PartOfDayOf(localHour)}";
        return string.IsNullOrWhiteSpace(firstName) ? greeting : $"{greeting}, {firstName.Trim()}";
    }

    public static string PlaceOf(string timeZoneId)
    {
        string city = timeZoneId[(timeZoneId.LastIndexOf('/') + 1)..];
        return city.Replace('_', ' ');
    }

    public static string DateLineOf(DateOnly date, string place) =>
        $"{date.ToString("dddd d MMMM", CultureInfo.InvariantCulture)} · {place}";

    public static string PendingTextOf(int count) => count switch
    {
        <= 0 => CaughtUpText,
        1 => PendingOneText,
        _ => PendingManyText
    };
}
