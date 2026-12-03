using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Shared.Contracts.Enums;

namespace Admin.Web.Models.ViewModels;

public class OrderHistoryViewModel
{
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

    public bool IsFiltered => Status is not null || From is not null || To is not null || !string.IsNullOrWhiteSpace(Search);

    public Dictionary<string, string> RouteFor(int page)
    {
        var route = new Dictionary<string, string>();
        if (Status is not null)
        {
            route["status"] = Status.Value.ToString();
        }

        if (From is not null)
        {
            route["from"] = From.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        if (To is not null)
        {
            route["to"] = To.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        if (!string.IsNullOrWhiteSpace(Search))
        {
            route["search"] = Search;
        }

        return PagerViewModel.WithPage(route, page);
    }

    public PagerViewModel Pager => new(Page, TotalPages, "Index", RouteFor);
}

public class OrderHistoryRowViewModel
{
    public Guid Id { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public DateTime PlacedAt { get; init; }
    public decimal Total { get; init; }
    public bool IsPaid { get; init; }
    public PaymentMethod PaymentMethod { get; init; }
    public OrderStatus Status { get; init; }
}
