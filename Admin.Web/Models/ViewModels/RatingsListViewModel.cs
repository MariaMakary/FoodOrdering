using Microsoft.AspNetCore.Mvc.Rendering;
using Shared.Contracts.Formatting;

namespace Admin.Web.Models.ViewModels;

public class RatingsListViewModel
{
    public Guid? DishId { get; init; }
    public int? Stars { get; init; }
    public int Page { get; init; } = 1;
    public int TotalPages { get; init; }
    public int TotalCount { get; init; }
    public IReadOnlyList<RatingRowViewModel> Rows { get; init; } = [];
    public IReadOnlyList<SelectListItem> Dishes { get; init; } = [];

    public bool IsFiltered => DishId is not null || Stars is not null;

    public string? SelectedDishName => Dishes.FirstOrDefault(d => d.Value == DishId?.ToString())?.Text;

    public string CountText => Plural.Count(TotalCount, "rating");

    public PagerViewModel Pager => new(Page, TotalPages, "Index", page =>
    {
        var route = new Dictionary<string, string>();
        if (DishId is not null)
        {
            route["dishId"] = DishId.Value.ToString();
        }

        if (Stars is not null)
        {
            route["stars"] = Stars.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return PagerViewModel.WithPage(route, page);
    });
}

public class RatingRowViewModel
{
    public Guid DishId { get; init; }
    public string DishName { get; init; } = string.Empty;
    public int Stars { get; init; }
    public string? Comment { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public DateTime RatedAt { get; init; }
}
