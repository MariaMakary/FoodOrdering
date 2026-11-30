namespace Admin.Web.Repositories;

public interface IReportRepository
{
    Task<List<ReportOrderRow>> GetOrdersAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);
    Task<List<DishQuantityRow>> GetTopDishesAsync(DateTime fromUtc, DateTime toUtc, int count, CancellationToken ct = default);
    Task<List<StatusChangeRow>> GetAcceptedAndReadyChangesAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);
}
