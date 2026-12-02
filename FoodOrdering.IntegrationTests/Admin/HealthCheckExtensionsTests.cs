using System.Net;
using Admin.Web;
using Admin.Web.Data;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(PostgresAndRabbitMqCollection.Name)]
public class HealthCheckExtensionsTests(PostgresFixture postgres, RabbitMqFixture rabbitMq)
    : HealthEndpointTestsBase(postgres, rabbitMq)
{
    private const string ProtectedPath = "/protected";

    [Fact]
    public async Task MapHealthEndpoint_ShouldAllowAnonymousRequests_WhenTheFallbackPolicyRequiresLogin()
    {
        await using WebApplication app = await StartAsync(await CreateDatabaseAsync());
        HttpClient client = app.GetTestClient();

        HttpResponseMessage protectedPage = await client.GetAsync(ProtectedPath);
        HttpResponseMessage health = await client.GetAsync(HealthPath);

        protectedPage.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        protectedPage.Headers.Location!.ToString().ShouldContain("/Account/Login");
        health.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    protected override async Task<string> CreateDatabaseAsync()
    {
        await using AdminDbContext context = await Postgres.CreateDbContextAsync<AdminDbContext>();
        return context.Database.GetConnectionString()!;
    }

    protected override void AddAppServices(IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AdminDbContext>(options => options.UseNpgsql(connectionString));
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddAdminHealthChecks(connectionString);
    }

    protected override void UseErrorPages(WebApplication app) => app.UseErrorPages();

    protected override void MapAppEndpoints(WebApplication app) =>
        app.MapGet(ProtectedPath, () => Results.Ok());

    protected override void MapHealthEndpoint(WebApplication app) => app.MapHealthEndpoint();
}
