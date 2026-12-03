using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.Contracts.Security;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace Admin.Web.Controllers;

public class AccountController(IAccountService accounts) : Controller
{
    public const string WrongCredentialsMessage = "Wrong email or password.";
    public static readonly string LockedOutMessage = SignInLockout.Message;
    public const string DisabledMessage = "This account is disabled. Ask an admin to turn it back on.";

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToHome();
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        SignInResult result = await accounts.LoginAsync(model);
        if (result.Succeeded)
        {
            if (model.ReturnUrl is not null && Url.IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return RedirectToHome();
        }

        ModelState.AddModelError(string.Empty, ErrorMessageFor(result));
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await accounts.LogoutAsync();
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();

    private static string ErrorMessageFor(SignInResult result)
    {
        if (result.IsLockedOut)
        {
            return LockedOutMessage;
        }

        return result.IsNotAllowed ? DisabledMessage : WrongCredentialsMessage;
    }

    private RedirectToActionResult RedirectToHome() =>
        RedirectToAction(nameof(DashboardController.Index), "Dashboard");
}
