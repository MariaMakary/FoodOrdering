namespace Admin.Web.Models.ViewModels;

public class DashboardViewModel
{
    public const int LatestOrdersCount = 5;

    public DateOnly Today { get; init; }
    public int TodayOrders { get; init; }
    public decimal TodayRevenue { get; init; }
    public int PendingOrders { get; init; }
    public double? AverageRating { get; init; }
    public IReadOnlyList<OrderHistoryRowViewModel> LatestOrders { get; init; } = [];
    public string UserRole { get; init; } = string.Empty;
}
