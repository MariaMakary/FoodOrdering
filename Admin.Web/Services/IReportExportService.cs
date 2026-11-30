namespace Admin.Web.Services;

public interface IReportExportService
{
    Task<ExportFile> ExportExcelAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default);
    Task<ExportFile> ExportPdfAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default);
}

public sealed record ExportFile(byte[] Content, string ContentType, string FileName);
