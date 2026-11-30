using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Microsoft.AspNetCore.Identity;

namespace Admin.Web.Services;

public class AccountService(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn) : IAccountService
{
    public async Task<SignInResult> LoginAsync(LoginViewModel model)
    {
        ApplicationUser? user = await users.FindByEmailAsync(model.Email.Trim());
        if (user is null)
        {
            return SignInResult.Failed;
        }

        SignInResult passwordCheck = await signIn.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure: true);
        if (!passwordCheck.Succeeded)
        {
            return passwordCheck;
        }

        if (!user.IsActive)
        {
            return SignInResult.NotAllowed;
        }

        await signIn.SignInAsync(user, model.RememberMe);
        return SignInResult.Success;
    }

    public Task LogoutAsync() => signIn.SignOutAsync();
}
