using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Web.Controllers;

public class MenuItemsController(IMenuService menu) : Controller
{
    [HttpGet]
    [Authorize(Policy = AdminPolicies.CanManageOrders)]
    public async Task<IActionResult> Index(Guid? categoryId, string? search, CancellationToken ct) =>
        View(await menu.GetMenuItemsAsync(categoryId, search, ct));

    [HttpGet]
    [Authorize(Policy = AdminPolicies.CanManageOrders)]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        MenuItemDetailsViewModel? item = await menu.GetMenuItemAsync(id, ct);
        return item is null ? NotFound() : View(item);
    }

    [HttpGet]
    [Authorize(Policy = AdminPolicies.AdminOnly)]
    public async Task<IActionResult> Create(CancellationToken ct) => View(await menu.NewMenuItemFormAsync(ct));

    [HttpPost]
    [Authorize(Policy = AdminPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MenuItemFormViewModel form, CancellationToken ct)
    {
        form.Id = null;
        if (!ModelState.IsValid)
        {
            return await ShowFormAsync(form, ct);
        }

        ServiceResult<Guid> result = await menu.CreateMenuItemAsync(form, ct);
        if (!result.Succeeded)
        {
            return await ShowFormAsync(form, ct, result.Error!);
        }

        TempData[TempDataKeys.Success] = $"\"{form.Name.Trim()}\" was added to the menu.";
        return RedirectToAction(nameof(Details), new { id = result.Value });
    }

    [HttpGet]
    [Authorize(Policy = AdminPolicies.AdminOnly)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        MenuItemFormViewModel? form = await menu.GetMenuItemFormAsync(id, ct);
        return form is null ? NotFound() : View(form);
    }

    [HttpPost]
    [Authorize(Policy = AdminPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, MenuItemFormViewModel form, CancellationToken ct)
    {
        form.Id = id;
        if (!ModelState.IsValid)
        {
            return await ShowFormAsync(form, ct);
        }

        ServiceResult result = await menu.UpdateMenuItemAsync(form, ct);
        if (result.Error == MenuErrors.MenuItemNotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            return await ShowFormAsync(form, ct, result.Error!);
        }

        TempData[TempDataKeys.Success] = $"\"{form.Name.Trim()}\" was saved.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    [Authorize(Policy = AdminPolicies.AdminOnly)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        MenuItemDetailsViewModel? item = await menu.GetMenuItemAsync(id, ct);
        return item is null ? NotFound() : View(item);
    }

    [HttpPost]
    [ActionName(nameof(Delete))]
    [Authorize(Policy = AdminPolicies.AdminOnly)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(Guid id, CancellationToken ct)
    {
        ServiceResult result = await menu.DeleteMenuItemAsync(id, ct);
        if (!result.Succeeded)
        {
            return NotFound();
        }

        TempData[TempDataKeys.Success] = "The dish was removed from the menu.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Policy = AdminPolicies.CanManageOrders)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleAvailability(Guid id, string? returnUrl, CancellationToken ct)
    {
        ServiceResult<bool> result = await menu.ToggleAvailabilityAsync(id, ct);
        if (!result.Succeeded)
        {
            return NotFound();
        }

        TempData[TempDataKeys.Success] = result.Value ? "The dish is available again." : "The dish is now sold out.";
        if (returnUrl is not null && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> ShowFormAsync(MenuItemFormViewModel form, CancellationToken ct, ServiceError? error = null)
    {
        if (error is not null)
        {
            ModelState.AddModelError(FieldFor(error), error.Message);
        }

        await menu.LoadCategoryChoicesAsync(form, ct);
        return View(form);
    }

    private static string FieldFor(ServiceError error)
    {
        if (error == MenuErrors.PhotoWrongType || error.Code == MenuErrors.PhotoTooLargeCode)
        {
            return nameof(MenuItemFormViewModel.Photo);
        }

        return error == MenuErrors.CategoryNotFound ? nameof(MenuItemFormViewModel.CategoryId) : string.Empty;
    }
}
