using Admin.Web.Models.Entities;
using Admin.Web.Options;
using Shared.Contracts.Enums;
using Shared.Contracts.Messages;

namespace Admin.Web.Services;

public static class MenuItemMessages
{
    public static MenuItemUpdated Snapshot(MenuItem item, MenuItemAction action, MenuOptions options, DateTime updatedAt) => new()
    {
        Action = action,
        MenuItemId = item.Id,
        Name = item.Name,
        Description = item.Description,
        Price = item.Price,
        PhotoUrl = FullPhotoUrl(item.PhotoUrl, options),
        IsVegetarian = item.IsVegetarian,
        IsAvailable = item.IsAvailable,
        Category = new CategoryDto
        {
            Id = item.Category.Id,
            Name = item.Category.Name,
            SortOrder = item.Category.SortOrder
        },
        Extras = item.Extras
            .OrderBy(e => e.Name)
            .Select(e => new MenuItemExtraDto { Id = e.Id, Name = e.Name, Price = e.Price })
            .ToList(),
        UpdatedAt = updatedAt
    };

    public static MenuItemUpdated Deleted(Guid menuItemId, DateTime updatedAt) => new()
    {
        Action = MenuItemAction.Deleted,
        MenuItemId = menuItemId,
        UpdatedAt = updatedAt
    };

    private static string? FullPhotoUrl(string? photoUrl, MenuOptions options)
    {
        if (photoUrl is null)
        {
            return null;
        }

        if (!Uri.TryCreate(options.PhotoBaseUrl, UriKind.Absolute, out Uri? baseUrl))
        {
            throw new InvalidOperationException(
                $"{MenuOptions.SectionName}:{nameof(MenuOptions.PhotoBaseUrl)} is missing. Set it in appsettings.json.");
        }

        return new Uri(baseUrl, photoUrl).ToString();
    }
}
