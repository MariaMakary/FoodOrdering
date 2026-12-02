using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Web.Controllers;

[Authorize(Policy = AdminPolicies.AdminOnly)]
public class CategoriesController(IMenuService menu) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await menu.GetCategoriesAsync(ct));

    [HttpGet]
    public IActionResult Create() => View(new CategoryViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CategoryViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        ServiceResult<Guid> result = await menu.CreateCategoryAsync(model, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(nameof(CategoryViewModel.Name), result.Error!.Message);
            return View(model);
        }

        TempData[TempDataKeys.Success] = $"Category \"{model.Name.Trim()}\" created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        CategoryViewModel? category = await menu.GetCategoryAsync(id, ct);
        return category is null ? NotFound() : View(category);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, CategoryViewModel model, CancellationToken ct)
    {
        model.Id = id;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        ServiceResult result = await menu.UpdateCategoryAsync(model, ct);
        if (result.Error == MenuErrors.CategoryNotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            ModelState.AddModelError(nameof(CategoryViewModel.Name), result.Error!.Message);
            return View(model);
        }

        TempData[TempDataKeys.Success] = $"Category \"{model.Name.Trim()}\" saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        CategoryViewModel? category = await menu.GetCategoryAsync(id, ct);
        return category is null ? NotFound() : View(category);
    }

    [HttpPost]
    [ActionName(nameof(Delete))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(Guid id, CancellationToken ct)
    {
        ServiceResult result = await menu.DeleteCategoryAsync(id, ct);
        if (result.Error == MenuErrors.CategoryNotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            TempData[TempDataKeys.Error] = result.Error!.Message;
            return RedirectToAction(nameof(Index));
        }

        TempData[TempDataKeys.Success] = "Category deleted.";
        return RedirectToAction(nameof(Index));
    }
}
