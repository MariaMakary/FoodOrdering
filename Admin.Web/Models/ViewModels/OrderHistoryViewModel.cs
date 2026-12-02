using System.ComponentModel.DataAnnotations;
using Shared.Contracts.Enums;

namespace Admin.Web.Models.ViewModels;

public class OrderHistoryViewModel
{
    public const int PageSize = 20;
    public const int SearchMaxLength = 100;

    public OrderStatus? Status { get; init; }

    [DataType(DataType.Date)]
    public DateOnly? From { get; init; }

    [DataType(DataType.Date)]
    public DateOnly? To { get; init; }

    [StringLength(SearchMaxLength)]
    public string? Search { get; init; }

    public int Page { get; init; } = 1;
    public int TotalPages { get; init; }
    public int TotalCount { get; init; }
    public IReadOnlyList<OrderHistoryRowViewModel> Rows { get; init; } = [];
}

public class OrderHistoryRowViewModel
{
    public Guid Id { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public DateTime PlacedAt { get; init; }
    public decimal Total { get; init; }
    public bool IsPaid { get; init; }
    public OrderStatus Status { get; init; }
}
