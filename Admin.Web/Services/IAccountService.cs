using Admin.Web.Models.ViewModels;
using Microsoft.AspNetCore.Identity;

namespace Admin.Web.Services;

public interface IAccountService
{
    Task<SignInResult> LoginAsync(LoginViewModel model);
    Task LogoutAsync();
}
