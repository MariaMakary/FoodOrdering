using System.Net;
using System.Security.Claims;
using Admin.Web;
using Admin.Web.Hubs;
using Admin.Web.Models.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Hubs;

public class AdminHubTests
{
    private const string NegotiatePath = AdminHub.Path + "/negotiate?negotiateVersion=1";
    private const string TestRoleHeader = "X-Test-Role";

    [Fact]
    public async Task Negotiate_ShouldReturnUnauthorized_WhenNotLoggedIn()
    {
        await using WebApplication app = await StartAsync();

        HttpResponseMessage response = await app.GetTestClient().PostAsync(NegotiatePath, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(AdminRoles.Admin)]
    [InlineData(AdminRoles.Staff)]
    [InlineData(AdminRoles.Manager)]
    public async Task Negotiate_ShouldSucceed_WhenAnyStaffMemberIsLoggedIn(string role)
    {
        await using WebApplication app = await StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, NegotiatePath);
        request.Headers.Add(TestRoleHeader, role);

        HttpResponseMessage response = await app.GetTestClient().SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("connectionToken");
    }

    private static async Task<WebApplication> StartAsync()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAdminIdentity();
        builder.Services.AddAdminSignalR();

        WebApplication app = builder.Build();
        app.UseRouting();
        app.Use((context, next) =>
        {
            if (context.Request.Headers.TryGetValue(TestRoleHeader, out var role))
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                        new Claim(ClaimTypes.Role, role.ToString())
                    ],
                    "Test"));
            }

            return next(context);
        });
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapHub<AdminHub>(AdminHub.Path);

        await app.StartAsync();
        return app;
    }
}
