using System.Security.Claims;
using Admin.Web;
using Admin.Web.Models.Identity;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin;

public class ServiceExtensionsTests
{
    [Theory]
    [InlineData(AdminPolicies.CanManageOrders, AdminRoles.Admin, true)]
    [InlineData(AdminPolicies.CanManageOrders, AdminRoles.Staff, true)]
    [InlineData(AdminPolicies.CanManageOrders, AdminRoles.Manager, false)]
    [InlineData(AdminPolicies.CanViewReports, AdminRoles.Admin, true)]
    [InlineData(AdminPolicies.CanViewReports, AdminRoles.Manager, true)]
    [InlineData(AdminPolicies.CanViewReports, AdminRoles.Staff, false)]
    [InlineData(AdminPolicies.AdminOnly, AdminRoles.Admin, true)]
    [InlineData(AdminPolicies.AdminOnly, AdminRoles.Staff, false)]
    [InlineData(AdminPolicies.AdminOnly, AdminRoles.Manager, false)]
    public async Task AddAdminIdentity_ShouldLetOnlyThePolicysRolesIn(string policy, string role, bool allowed)
    {
        using ServiceProvider services = NewServices();
        IAuthorizationService authorization = services.GetRequiredService<IAuthorizationService>();

        AuthorizationResult result = await authorization.AuthorizeAsync(SignedInAs(role), policy);

        result.Succeeded.ShouldBe(allowed);
    }

    [Fact]
    public async Task AddAdminIdentity_ShouldRequireALoginOnEveryPageWithoutItsOwnRule()
    {
        using ServiceProvider services = NewServices();
        AuthorizationPolicy? fallback = await services.GetRequiredService<IAuthorizationPolicyProvider>().GetFallbackPolicyAsync();
        IAuthorizationService authorization = services.GetRequiredService<IAuthorizationService>();

        fallback.ShouldNotBeNull();
        (await authorization.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), fallback)).Succeeded.ShouldBeFalse();
        (await authorization.AuthorizeAsync(SignedInAs(AdminRoles.Staff), fallback)).Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void AddAdminIdentity_ShouldUseTheAdminCookieNameAndAccountPages()
    {
        using ServiceProvider services = NewServices();

        CookieAuthenticationOptions cookie = services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);

        cookie.Cookie.Name.ShouldBe("FoodOrdering.Admin.Auth");
        cookie.LoginPath.Value.ShouldBe("/Account/Login");
        cookie.AccessDeniedPath.Value.ShouldBe("/Account/AccessDenied");
    }

    private static ServiceProvider NewServices() =>
        new ServiceCollection().AddLogging().AddAdminIdentity().BuildServiceProvider();

    private static ClaimsPrincipal SignedInAs(string role) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "someone@demo.com"), new Claim(ClaimTypes.Role, role)], "Test"));
}
