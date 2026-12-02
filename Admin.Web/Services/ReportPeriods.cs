using Admin.Web.Models.ViewModels;

namespace Admin.Web.Services;

public static class ReportPeriods
{
    public const string Last7Days = "Last 7 days";
    public const string Last30Days = "Last 30 days";
    public const string ThisMonth = "This month";

    public static IReadOnlyList<ReportPeriodViewModel> For(DateOnly today, DateOnly from, DateOnly to) =>
    [
        Period(Last7Days, today.AddDays(-6), today, from, to),
        Period(Last30Days, today.AddDays(-29), today, from, to),
        Period(ThisMonth, new DateOnly(today.Year, today.Month, 1), today, from, to)
    ];

    private static ReportPeriodViewModel Period(string label, DateOnly first, DateOnly last, DateOnly from, DateOnly to) =>
        new(label, first, last, first == from && last == to);
}
