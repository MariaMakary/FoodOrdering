using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Web.Controllers;

[Authorize(Policy = AdminPolicies.AdminOnly)]
public class StaffController(IStaffService staff) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await staff.GetStaffAsync(User.GetStaffUserId()));

    [HttpGet]
    public IActionResult Create() => View(staff.NewForm());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StaffFormViewModel form)
    {
        form.Id = null;
        form.Roles = AdminRoles.All;
        if (!ModelState.IsValid)
        {
            return View(form);
        }

        ServiceResult<Guid> result = await staff.CreateAsync(form);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!.Message);
            return View(form);
        }

        TempData[TempDataKeys.Success] = $"{form.FirstName.Trim()} can now log in as {form.Role}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        StaffFormViewModel? form = await staff.GetFormAsync(id, User.GetStaffUserId());
        return form is null ? NotFound() : View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, StaffFormViewModel form)
    {
        Guid currentUserId = User.GetStaffUserId();
        form.Id = id;
        form.Password = null;
        form.Roles = AdminRoles.All;
        form.IsCurrentUser = id == currentUserId;
        ModelState.Remove(nameof(StaffFormViewModel.Password));
        if (!ModelState.IsValid)
        {
            return View(form);
        }

        ServiceResult result = await staff.UpdateAsync(form, currentUserId);
        if (result.Error == StaffErrors.NotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!.Message);
            return View(form);
        }

        TempData[TempDataKeys.Success] = $"{form.FirstName.Trim()}'s account was saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(Guid id)
    {
        StaffFormViewModel? form = await staff.GetFormAsync(id, User.GetStaffUserId());
        return form is null ? NotFound() : View(form);
    }

    [HttpPost]
    [ActionName(nameof(Delete))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(Guid id)
    {
        ServiceResult result = await staff.DeleteAsync(id, User.GetStaffUserId());
        if (result.Error == StaffErrors.NotFound)
        {
            return NotFound();
        }

        if (result.Succeeded)
        {
            TempData[TempDataKeys.Success] = "The account was deleted.";
        }
        else
        {
            TempData[TempDataKeys.Error] = result.Error?.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(Guid id)
    {
        ServiceResult<StaffPasswordResetViewModel> result = await staff.ResetPasswordAsync(id);
        if (result.Error == StaffErrors.NotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            TempData[TempDataKeys.Error] = result.Error?.Message;
            return RedirectToAction(nameof(Index));
        }

        Response.Headers.CacheControl = "no-store";
        return View("PasswordReset", result.Value);
    }
}
