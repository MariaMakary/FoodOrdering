namespace Admin.Web.Services;

public static class MenuErrors
{
    public static readonly ServiceError CategoryNotFound =
        new(nameof(CategoryNotFound), "This category doesn't exist.");

    public static readonly ServiceError CategoryNameTaken =
        new(nameof(CategoryNameTaken), "A category with this name already exists.");

    public static readonly ServiceError CategoryHasDishes =
        new(nameof(CategoryHasDishes), "This category still has dishes. Move or delete them first.");

    public static readonly ServiceError CategoryHasOldDishes =
        new(nameof(CategoryHasOldDishes),
            "This category can't be deleted because old orders still point to its deleted dishes. Rename it instead.");

    public static readonly ServiceError MenuItemNotFound =
        new(nameof(MenuItemNotFound), "This dish doesn't exist.");

    public static readonly ServiceError ExtraNotFound =
        new(nameof(ExtraNotFound), "One of the extras no longer exists. Reload the page and try again.");

    public static readonly ServiceError PhotoWrongType =
        new(nameof(PhotoWrongType), "The photo must be a JPG or PNG image.");

    public const string PhotoTooLargeCode = "PhotoTooLarge";

    public static ServiceError PhotoTooLarge(long maxBytes) =>
        new(PhotoTooLargeCode, $"The photo must be {PhotoSize.Text(maxBytes)} or smaller.");
}
