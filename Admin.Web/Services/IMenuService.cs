using Admin.Web.Models.ViewModels;

namespace Admin.Web.Services;

public interface IMenuService
{
    Task<List<CategoryViewModel>> GetCategoriesAsync(CancellationToken ct = default);
    Task<CategoryViewModel?> GetCategoryAsync(Guid id, CancellationToken ct = default);
    Task<ServiceResult<Guid>> CreateCategoryAsync(CategoryViewModel model, CancellationToken ct = default);
    Task<ServiceResult> UpdateCategoryAsync(CategoryViewModel model, CancellationToken ct = default);
    Task<ServiceResult> DeleteCategoryAsync(Guid id, CancellationToken ct = default);

    Task<MenuItemListViewModel> GetMenuItemsAsync(Guid? categoryId, string? search, CancellationToken ct = default);
    Task<MenuItemDetailsViewModel?> GetMenuItemAsync(Guid id, CancellationToken ct = default);
    Task<MenuItemFormViewModel> NewMenuItemFormAsync(CancellationToken ct = default);
    Task<MenuItemFormViewModel?> GetMenuItemFormAsync(Guid id, CancellationToken ct = default);
    Task LoadCategoryChoicesAsync(MenuItemFormViewModel form, CancellationToken ct = default);
    Task<ServiceResult<Guid>> CreateMenuItemAsync(MenuItemFormViewModel form, CancellationToken ct = default);
    Task<ServiceResult> UpdateMenuItemAsync(MenuItemFormViewModel form, CancellationToken ct = default);
    Task<ServiceResult> DeleteMenuItemAsync(Guid id, CancellationToken ct = default);
    Task<ServiceResult<bool>> ToggleAvailabilityAsync(Guid id, CancellationToken ct = default);
}
