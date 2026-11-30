namespace Admin.Web.Models.Dtos;

public class ReportDataDto
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public ReportSummaryDto Summary { get; init; } = new();
    public ChartSeriesDto<int> OrdersPerDay { get; init; } = new();
    public ChartSeriesDto<int> OrdersPerHour { get; init; } = new();
    public ChartSeriesDto<int> TopDishes { get; init; } = new();
    public ChartSeriesDto<decimal> RevenuePerDay { get; init; } = new();
    public ChartSeriesDto<int> OrdersByStatus { get; init; } = new();
}

public class ReportSummaryDto
{
    public int TotalOrders { get; init; }
    public decimal Revenue { get; init; }
    public decimal AverageOrderValue { get; init; }
    public double? AveragePrepMinutes { get; init; }
    public double CancellationRate { get; init; }
}

public class ChartSeriesDto<T>
{
    public IReadOnlyList<string> Labels { get; init; } = [];
    public IReadOnlyList<T> Values { get; init; } = [];
}
