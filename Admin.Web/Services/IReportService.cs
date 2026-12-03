using Admin.Web.Models.Dtos;
using Admin.Web.Models.ViewModels;

namespace Admin.Web.Services;

public interface IReportService
{
    Task<ReportDataDto> GetReportAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default);
    Task<ReportsViewModel> GetPageAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default);
    Task<ReportExportDto> GetExportAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default);
    DateTime GetRestaurantNow();
}
