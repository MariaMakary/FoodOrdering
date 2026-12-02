using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Shared.Contracts.Enums;

namespace Admin.Web.Models.ViewModels;

public class OrderHistoryViewModel
{
    public const int PageSize = 20;
    public const int SearchMaxLength = 100;
    public const int PageLinkRadius = 2;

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

        route["page"] = page.ToString(CultureInfo.InvariantCulture);
        return route;
    }

    public IReadOnlyList<int?> PageLinks()
    {
        var links = new List<int?>();
        for (int page = 1; page <= TotalPages; page++)
        {
            bool shown = page == 1 || page == TotalPages || Math.Abs(page - Page) <= PageLinkRadius;
            if (shown)
            {
                links.Add(page);
            }
            else if (links.Count > 0 && links[^1] is not null)
            {
                links.Add(null);
            }
        }

        return links;
    }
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
