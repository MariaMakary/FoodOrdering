using Microsoft.AspNetCore.Mvc.Rendering;

namespace Admin.Web.Models.ViewModels;

public class MenuItemListViewModel
{
    public Guid? CategoryId { get; init; }
    public string? Search { get; init; }
    public IReadOnlyList<SelectListItem> Categories { get; init; } = [];
    public IReadOnlyList<MenuItemDetailsViewModel> Items { get; init; } = [];
}

public class MenuItemDetailsViewModel
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public decimal Price { get; init; }
    public string? PhotoUrl { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public bool IsVegetarian { get; init; }
    public bool IsAvailable { get; init; }
    public IReadOnlyList<MenuItemExtraViewModel> Extras { get; init; } = [];
}

public record MenuItemExtraViewModel(string Name, decimal Price);
