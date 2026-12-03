using System.ComponentModel.DataAnnotations;

namespace Client.Web.Models.ViewModels;

public class MenuIndexViewModel
{
    public const int SearchMaxLength = 100;

    public IReadOnlyList<MenuCategoryViewModel> Categories { get; set; } = [];

    public IReadOnlyList<DishCardViewModel> Dishes { get; set; } = [];

    public RecommendationsViewModel Recommendations { get; set; } = RecommendationsViewModel.None;

    [Display(Name = "Category")]
    public Guid? SelectedCategoryId { get; set; }

    [StringLength(SearchMaxLength)]
    [Display(Name = "Search")]
    public string? Search { get; set; }

    [Display(Name = "Vegetarian only")]
    public bool Vegetarian { get; set; }

    [Range(typeof(decimal), "0", "10000")]
    [DataType(DataType.Currency)]
    [Display(Name = "Max price")]
    public decimal? MaxPrice { get; set; }

    public IReadOnlyList<MenuGroupViewModel> Groups => Categories
        .Select(c => new MenuGroupViewModel(c, Dishes.Where(d => d.CategoryName == c.Name).ToList()))
        .Where(g => g.Dishes.Count > 0)
        .ToList();
}

public sealed record MenuGroupViewModel(MenuCategoryViewModel Category, IReadOnlyList<DishCardViewModel> Dishes);
