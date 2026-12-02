using Admin.Web.Models.Dtos;

namespace Admin.Web.Models.ViewModels;

public class ReportsViewModel
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public ReportSummaryDto Summary { get; init; } = new();
    public IReadOnlyList<ReportPeriodViewModel> Periods { get; init; } = [];
}

public sealed record ReportPeriodViewModel(string Label, DateOnly From, DateOnly To, bool IsSelected);
