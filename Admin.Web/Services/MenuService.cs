using Admin.Web.Models.Entities;
using Admin.Web.Models.ViewModels;
using Admin.Web.Options;
using Admin.Web.Repositories;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Options;
using Shared.Contracts.Enums;
using Shared.Persistence.Outbox;

namespace Admin.Web.Services;

public class MenuService(
    ICategoryRepository categories,
    IMenuItemRepository menuItems,
    IMenuPhotoStorage photos,
    IOutbox outbox,
    IOptions<MenuOptions> menuOptions,
    ILogger<MenuService> logger) : IMenuService
{
    private readonly MenuOptions _options = menuOptions.Value;

    public async Task<List<CategoryViewModel>> GetCategoriesAsync(CancellationToken ct = default)
    {
        List<Category> all = await categories.GetAllAsync(ct);
        Dictionary<Guid, int> dishCounts = await categories.CountActiveDishesAsync(ct);

        return all.Select(c => ToViewModel(c, dishCounts.GetValueOrDefault(c.Id))).ToList();
    }

    public async Task<CategoryViewModel?> GetCategoryAsync(Guid id, CancellationToken ct = default)
    {
        Category? category = await categories.GetByIdAsync(id, ct);
        if (category is null)
        {
            return null;
        }

        CategoryViewModel model = ToViewModel(category, await categories.CountDishesAsync(id, includeDeleted: false, ct));
        model.HasOldDishes = model.DishCount == 0 && await categories.CountDishesAsync(id, includeDeleted: true, ct) > 0;
        return model;
    }

    public async Task<ServiceResult<Guid>> CreateCategoryAsync(CategoryViewModel model, CancellationToken ct = default)
    {
        string name = model.Name.Trim();
        if (await categories.NameExistsAsync(name, exceptId: null, ct))
        {
            return ServiceResult<Guid>.Failure(MenuErrors.CategoryNameTaken);
        }

        var category = new Category { Id = Guid.NewGuid(), Name = name, SortOrder = model.SortOrder };
        categories.Add(category);
        if (!await categories.TrySaveChangesAsync(ct))
        {
            return ServiceResult<Guid>.Failure(MenuErrors.CategoryNameTaken);
        }

        logger.LogInformation("Category {CategoryId} {CategoryName} created", category.Id, category.Name);
        return ServiceResult<Guid>.Success(category.Id);
    }

    public async Task<ServiceResult> UpdateCategoryAsync(CategoryViewModel model, CancellationToken ct = default)
    {
        Category? category = await categories.GetByIdAsync(model.Id, ct);
        if (category is null)
        {
            return ServiceResult.Failure(MenuErrors.CategoryNotFound);
        }

        string name = model.Name.Trim();
        if (await categories.NameExistsAsync(name, category.Id, ct))
        {
            return ServiceResult.Failure(MenuErrors.CategoryNameTaken);
        }

        bool changed = category.Name != name || category.SortOrder != model.SortOrder;
        category.Name = name;
        category.SortOrder = model.SortOrder;

        int sent = 0;
        if (changed)
        {
            DateTime now = DateTime.UtcNow;
            foreach (MenuItem dish in await menuItems.GetByCategoryAsync(category.Id, ct))
            {
                outbox.Add(MenuItemMessages.Snapshot(dish, MenuItemAction.Updated, _options, now));
                sent++;
            }
        }

        if (!await categories.TrySaveChangesAsync(ct))
        {
            return ServiceResult.Failure(MenuErrors.CategoryNameTaken);
        }

        logger.LogInformation("Category {CategoryId} saved as {CategoryName} at position {SortOrder}, {MessageCount} dish updates queued",
            category.Id, category.Name, category.SortOrder, sent);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> DeleteCategoryAsync(Guid id, CancellationToken ct = default)
    {
        Category? category = await categories.GetByIdAsync(id, ct);
        if (category is null)
        {
            return ServiceResult.Failure(MenuErrors.CategoryNotFound);
        }

        if (await categories.CountDishesAsync(id, includeDeleted: false, ct) > 0)
        {
            return ServiceResult.Failure(MenuErrors.CategoryHasDishes);
        }

        if (await categories.CountDishesAsync(id, includeDeleted: true, ct) > 0)
        {
            return ServiceResult.Failure(MenuErrors.CategoryHasOldDishes);
        }

        categories.Remove(category);
        await categories.TrySaveChangesAsync(ct);

        logger.LogInformation("Category {CategoryId} {CategoryName} deleted", category.Id, category.Name);
        return ServiceResult.Success();
    }

    public async Task<MenuItemListViewModel> GetMenuItemsAsync(Guid? categoryId, string? search, CancellationToken ct = default)
    {
        List<MenuItem> items = await menuItems.SearchAsync(categoryId, search, ct);
        (int dishes, int soldOut) = await menuItems.CountActiveAsync(ct);

        return new MenuItemListViewModel
        {
            CategoryId = categoryId,
            Search = search,
            DishCount = dishes,
            SoldOutCount = soldOut,
            Categories = await CategoryChoicesAsync(ct),
            Items = items.Select(ToDetails).ToList()
        };
    }

    public async Task<MenuItemDetailsViewModel?> GetMenuItemAsync(Guid id, CancellationToken ct = default)
    {
        MenuItem? item = await menuItems.GetByIdAsync(id, ct);
        return item is null ? null : ToDetails(item);
    }

    public async Task<MenuItemFormViewModel> NewMenuItemFormAsync(CancellationToken ct = default) =>
        new() { Categories = await CategoryChoicesAsync(ct), MaxPhotoBytes = _options.MaxPhotoBytes };

    public async Task<MenuItemFormViewModel?> GetMenuItemFormAsync(Guid id, CancellationToken ct = default)
    {
        MenuItem? item = await menuItems.GetByIdAsync(id, ct);
        if (item is null)
        {
            return null;
        }

        return new MenuItemFormViewModel
        {
            Id = item.Id,
            Name = item.Name,
            Description = item.Description,
            Price = item.Price,
            CategoryId = item.CategoryId,
            IsVegetarian = item.IsVegetarian,
            IsAvailable = item.IsAvailable,
            PhotoUrl = item.PhotoUrl,
            Extras = item.Extras
                .OrderBy(e => e.Name)
                .Select(e => new MenuItemExtraFormViewModel { Id = e.Id, Name = e.Name, Price = e.Price })
                .ToList(),
            Categories = await CategoryChoicesAsync(ct),
            MaxPhotoBytes = _options.MaxPhotoBytes
        };
    }

    public async Task LoadCategoryChoicesAsync(MenuItemFormViewModel form, CancellationToken ct = default)
    {
        form.Categories = await CategoryChoicesAsync(ct);
        form.MaxPhotoBytes = _options.MaxPhotoBytes;
    }

    public async Task<ServiceResult<Guid>> CreateMenuItemAsync(MenuItemFormViewModel form, CancellationToken ct = default)
    {
        Category? category = await categories.GetByIdAsync(form.CategoryId.GetValueOrDefault(), ct);
        if (category is null)
        {
            return ServiceResult<Guid>.Failure(MenuErrors.CategoryNotFound);
        }

        ServiceResult<string?> photoCheck = await CheckPhotoAsync(form.Photo, ct);
        if (!photoCheck.Succeeded)
        {
            return ServiceResult<Guid>.Failure(photoCheck.Error!);
        }

        var item = new MenuItem { Id = Guid.NewGuid(), Category = category, CategoryId = category.Id };
        CopyFields(form, item);
        foreach (MenuItemExtraFormViewModel row in FilledExtras(form))
        {
            item.Extras.Add(NewExtra(item.Id, row));
        }

        string? savedPhoto = await SavePhotoAsync(form.Photo, photoCheck.Value, ct);
        item.PhotoUrl = savedPhoto;

        menuItems.Add(item);
        outbox.Add(MenuItemMessages.Snapshot(item, MenuItemAction.Created, _options, DateTime.UtcNow));
        await SaveOrDeletePhotoAsync(savedPhoto, ct);

        logger.LogInformation("Dish {MenuItemId} {MenuItemName} created in {CategoryName}", item.Id, item.Name, category.Name);
        return ServiceResult<Guid>.Success(item.Id);
    }

    public async Task<ServiceResult> UpdateMenuItemAsync(MenuItemFormViewModel form, CancellationToken ct = default)
    {
        MenuItem? item = await menuItems.GetByIdAsync(form.Id.GetValueOrDefault(), ct);
        if (item is null)
        {
            return ServiceResult.Failure(MenuErrors.MenuItemNotFound);
        }

        if (item.CategoryId != form.CategoryId)
        {
            Category? category = await categories.GetByIdAsync(form.CategoryId.GetValueOrDefault(), ct);
            if (category is null)
            {
                return ServiceResult.Failure(MenuErrors.CategoryNotFound);
            }

            item.Category = category;
            item.CategoryId = category.Id;
        }

        ServiceResult<string?> photoCheck = await CheckPhotoAsync(form.Photo, ct);
        if (!photoCheck.Succeeded)
        {
            return ServiceResult.Failure(photoCheck.Error!);
        }

        ServiceResult extrasResult = ApplyExtras(item, FilledExtras(form));
        if (!extrasResult.Succeeded)
        {
            return extrasResult;
        }

        CopyFields(form, item);
        string? oldPhoto = item.PhotoUrl;
        string? savedPhoto = await SavePhotoAsync(form.Photo, photoCheck.Value, ct);
        if (savedPhoto is not null)
        {
            item.PhotoUrl = savedPhoto;
        }

        outbox.Add(MenuItemMessages.Snapshot(item, MenuItemAction.Updated, _options, DateTime.UtcNow));
        await SaveOrDeletePhotoAsync(savedPhoto, ct);

        if (savedPhoto is not null && oldPhoto is not null)
        {
            photos.Delete(oldPhoto);
        }

        logger.LogInformation("Dish {MenuItemId} {MenuItemName} updated", item.Id, item.Name);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> DeleteMenuItemAsync(Guid id, CancellationToken ct = default)
    {
        MenuItem? item = await menuItems.GetByIdAsync(id, ct);
        if (item is null)
        {
            return ServiceResult.Failure(MenuErrors.MenuItemNotFound);
        }

        item.IsDeleted = true;
        outbox.Add(MenuItemMessages.Deleted(item.Id, DateTime.UtcNow));
        await menuItems.SaveChangesAsync(ct);

        logger.LogInformation("Dish {MenuItemId} {MenuItemName} deleted", item.Id, item.Name);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult<bool>> ToggleAvailabilityAsync(Guid id, CancellationToken ct = default)
    {
        MenuItem? item = await menuItems.GetByIdAsync(id, ct);
        if (item is null)
        {
            return ServiceResult<bool>.Failure(MenuErrors.MenuItemNotFound);
        }

        item.IsAvailable = !item.IsAvailable;
        outbox.Add(MenuItemMessages.Snapshot(item, MenuItemAction.Updated, _options, DateTime.UtcNow));
        await menuItems.SaveChangesAsync(ct);

        logger.LogInformation("Dish {MenuItemId} {MenuItemName} is now {Availability}",
            item.Id, item.Name, item.IsAvailable ? "available" : "sold out");
        return ServiceResult<bool>.Success(item.IsAvailable);
    }

    private ServiceResult ApplyExtras(MenuItem item, IReadOnlyList<MenuItemExtraFormViewModel> rows)
    {
        HashSet<Guid> keptIds = rows.Where(r => r.Id is not null).Select(r => r.Id!.Value).ToHashSet();
        if (keptIds.Any(id => item.Extras.All(e => e.Id != id)))
        {
            return ServiceResult.Failure(MenuErrors.ExtraNotFound);
        }

        foreach (MenuItemExtra removed in item.Extras.Where(e => !keptIds.Contains(e.Id)).ToList())
        {
            item.Extras.Remove(removed);
            menuItems.RemoveExtra(removed);
        }

        foreach (MenuItemExtraFormViewModel row in rows)
        {
            MenuItemExtra? existing = row.Id is null ? null : item.Extras.Single(e => e.Id == row.Id);
            if (existing is null)
            {
                MenuItemExtra extra = NewExtra(item.Id, row);
                item.Extras.Add(extra);
                menuItems.AddExtra(extra);
                continue;
            }

            existing.Name = row.Name!.Trim();
            existing.Price = row.Price;
        }

        return ServiceResult.Success();
    }

    private async Task<ServiceResult<string?>> CheckPhotoAsync(IFormFile? photo, CancellationToken ct)
    {
        if (photo is null || photo.Length == 0)
        {
            return ServiceResult<string?>.Success(null);
        }

        ServiceResult<string> check = await MenuPhotoRules.GetExtensionAsync(photo, _options.MaxPhotoBytes, ct);
        return check.Succeeded
            ? ServiceResult<string?>.Success(check.Value)
            : ServiceResult<string?>.Failure(check.Error!);
    }

    private async Task<string?> SavePhotoAsync(IFormFile? photo, string? extension, CancellationToken ct) =>
        photo is null || extension is null ? null : await photos.SaveAsync(photo, extension, ct);

    private async Task SaveOrDeletePhotoAsync(string? savedPhoto, CancellationToken ct)
    {
        try
        {
            await menuItems.SaveChangesAsync(ct);
        }
        catch
        {
            if (savedPhoto is not null)
            {
                photos.Delete(savedPhoto);
            }

            throw;
        }
    }

    private async Task<IReadOnlyList<SelectListItem>> CategoryChoicesAsync(CancellationToken ct) =>
        (await categories.GetAllAsync(ct)).Select(c => new SelectListItem(c.Name, c.Id.ToString())).ToList();

    private static List<MenuItemExtraFormViewModel> FilledExtras(MenuItemFormViewModel form) =>
        form.Extras.Where(e => !string.IsNullOrWhiteSpace(e.Name)).ToList();

    private static MenuItemExtra NewExtra(Guid menuItemId, MenuItemExtraFormViewModel row) => new()
    {
        Id = Guid.NewGuid(),
        MenuItemId = menuItemId,
        Name = row.Name!.Trim(),
        Price = row.Price
    };

    private static void CopyFields(MenuItemFormViewModel form, MenuItem item)
    {
        item.Name = form.Name.Trim();
        item.Description = string.IsNullOrWhiteSpace(form.Description) ? null : form.Description.Trim();
        item.Price = form.Price;
        item.IsVegetarian = form.IsVegetarian;
        item.IsAvailable = form.IsAvailable;
    }

    private static CategoryViewModel ToViewModel(Category category, int dishCount) => new()
    {
        Id = category.Id,
        Name = category.Name,
        SortOrder = category.SortOrder,
        DishCount = dishCount
    };

    private static MenuItemDetailsViewModel ToDetails(MenuItem item) => new()
    {
        Id = item.Id,
        Name = item.Name,
        Description = item.Description,
        Price = item.Price,
        PhotoUrl = item.PhotoUrl,
        CategoryName = item.Category.Name,
        IsVegetarian = item.IsVegetarian,
        IsAvailable = item.IsAvailable,
        Extras = item.Extras.OrderBy(e => e.Name).Select(e => new MenuItemExtraViewModel(e.Name, e.Price)).ToList()
    };
}
