using Admin.Web.Models.Dtos;

namespace Admin.Web.Services;

public interface IReportService
{
    Task<ReportDataDto> GetReportAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default);
    Task<ReportExportDto> GetExportAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default);
    DateTime GetRestaurantNow();
}
