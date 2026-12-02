using Microsoft.AspNetCore.Mvc.Rendering;

namespace Admin.Web.Models.ViewModels;

public class RatingsListViewModel
{
    public const int PageSize = 20;

    public Guid? DishId { get; init; }
    public int? Stars { get; init; }
    public int Page { get; init; } = 1;
    public int TotalPages { get; init; }
    public int TotalCount { get; init; }
    public IReadOnlyList<RatingRowViewModel> Rows { get; init; } = [];
    public IReadOnlyList<SelectListItem> Dishes { get; init; } = [];

    public bool IsFiltered => DishId is not null || Stars is not null;

    public string? SelectedDishName => Dishes.FirstOrDefault(d => d.Value == DishId?.ToString())?.Text;

    public string CountText => TotalCount == 1 ? "1 rating" : $"{TotalCount} ratings";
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
