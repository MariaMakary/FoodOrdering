using Shared.Contracts.Enums;

namespace Admin.Web.Models.Dtos;

public class ReportExportDto
{
    public ReportDataDto Report { get; init; } = new();
    public IReadOnlyList<ReportOrderLineDto> Orders { get; init; } = [];
}

public class ReportOrderLineDto
{
    public string OrderNumber { get; init; } = string.Empty;
    public DateTime PlacedAtLocal { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public OrderStatus Status { get; init; }
    public PaymentStatus PaymentStatus { get; init; }
    public decimal Total { get; init; }
}
