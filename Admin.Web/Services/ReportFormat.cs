using System.Globalization;

namespace Admin.Web.Services;

public static class ReportFormat
{
    public const string NoValue = "-";

    public static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Money(decimal amount) => "$" + amount.ToString("#,##0.00", CultureInfo.InvariantCulture);

    public static string Count(int count) => count.ToString("#,##0", CultureInfo.InvariantCulture);

    public static string Minutes(double? minutes) =>
        minutes is null ? NoValue : minutes.Value.ToString("0.0", CultureInfo.InvariantCulture) + " min";

    public static string Percent(double rate) => (rate * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    public static string Range(DateOnly from, DateOnly to) => $"{Day(from)} to {Day(to)}";

    public static string DayCount(DateOnly from, DateOnly to)
    {
        int days = to.DayNumber - from.DayNumber + 1;
        return days == 1 ? "1 day" : $"{days} days";
    }
}
