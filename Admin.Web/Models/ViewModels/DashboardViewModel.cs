using Shared.Contracts.Enums;

namespace Admin.Web.Models.ViewModels;

public class DashboardViewModel
{
    public const int LatestOrdersCount = 5;

    public DateOnly Today { get; init; }
    public string Greeting { get; init; } = string.Empty;
    public string DateLine { get; init; } = string.Empty;
    public int TodayOrders { get; init; }
    public decimal TodayRevenue { get; init; }
    public int PendingOrders { get; init; }
    public string PendingText { get; init; } = string.Empty;
    public double? AverageRating { get; init; }
    public IReadOnlyList<DashboardOrderViewModel> LatestOrders { get; init; } = [];
    public string UserRole { get; init; } = string.Empty;
}

public class DashboardOrderViewModel
{
    public Guid Id { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public TimeOnly PlacedAtLocal { get; init; }
    public decimal Total { get; init; }
    public OrderStatus Status { get; init; }
}
