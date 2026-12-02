using Microsoft.AspNetCore.Mvc.Rendering;

namespace Admin.Web.Models.ViewModels;

public class MenuItemListViewModel
{
    public Guid? CategoryId { get; init; }
    public string? Search { get; init; }
    public int DishCount { get; init; }
    public int SoldOutCount { get; init; }
    public IReadOnlyList<SelectListItem> Categories { get; init; } = [];
    public IReadOnlyList<MenuItemDetailsViewModel> Items { get; init; } = [];
}

public class MenuItemDetailsViewModel
{
    private static readonly string[] TileTints = ["zest", "basil", "peel"];

    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public decimal Price { get; init; }
    public string? PhotoUrl { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public bool IsVegetarian { get; init; }
    public bool IsAvailable { get; init; }
    public IReadOnlyList<MenuItemExtraViewModel> Extras { get; init; } = [];

    public string Initial => Name.Length == 0 ? "?" : Name[..1].ToUpperInvariant();

    public string ExtrasText => Extras.Count == 0 ? "No extras" : string.Join(" · ", Extras.Select(e => e.Name));

    public string Tint => TileTints[Name.Sum(c => (int)c) % TileTints.Length];
}

public record MenuItemExtraViewModel(string Name, decimal Price);
