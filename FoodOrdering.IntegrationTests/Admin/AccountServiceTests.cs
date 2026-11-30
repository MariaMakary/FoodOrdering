using Admin.Web;
using Admin.Web.Data;
using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(PostgresCollection.Name)]
public class AccountServiceTests(PostgresFixture postgres)
{
    private const string Password = "Demo1234";

    [Fact]
    public async Task LoginAsync_ShouldSignTheStaffMemberIn_WhenThePasswordIsRight()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = await NewSeededServicesAsync(connectionString);
        await using AsyncServiceScope scope = NewRequestScope(services, out HttpContext httpContext);

        SignInResult result = await scope.ServiceProvider.GetRequiredService<IAccountService>()
            .LoginAsync(new LoginViewModel { Email = " staff@demo.com ", Password = Password });

        result.Succeeded.ShouldBeTrue();
        httpContext.Response.Headers.SetCookie.ToString().ShouldContain(ServiceExtensions.AuthCookieName);
    }

    [Fact]
    public async Task LoginAsync_ShouldFail_WhenThePasswordIsWrong()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = await NewSeededServicesAsync(connectionString);

        SignInResult result = await LoginAsync(services, "staff@demo.com", "Wrong1234");

        result.Succeeded.ShouldBeFalse();
        result.IsNotAllowed.ShouldBeFalse();
        result.IsLockedOut.ShouldBeFalse();
    }

    [Fact]
    public async Task LoginAsync_ShouldFail_WhenTheEmailIsUnknown()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = await NewSeededServicesAsync(connectionString);

        SignInResult result = await LoginAsync(services, "nobody@demo.com", Password);

        result.Succeeded.ShouldBeFalse();
        result.IsNotAllowed.ShouldBeFalse();
    }

    [Fact]
    public async Task LoginAsync_ShouldRefuseTheLoginWithoutACookie_WhenTheUserIsDisabled()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = await NewSeededServicesAsync(connectionString);
        await DisableAsync(connectionString, "staff@demo.com");
        await using AsyncServiceScope scope = NewRequestScope(services, out HttpContext httpContext);

        SignInResult result = await scope.ServiceProvider.GetRequiredService<IAccountService>()
            .LoginAsync(new LoginViewModel { Email = "staff@demo.com", Password = Password });

        result.Succeeded.ShouldBeFalse();
        result.IsNotAllowed.ShouldBeTrue();
        httpContext.Response.Headers.SetCookie.ToString().ShouldNotContain(ServiceExtensions.AuthCookieName);
    }

    [Fact]
    public async Task LoginAsync_ShouldNotSayTheAccountIsDisabled_WhenTheDisabledUsersPasswordIsWrong()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = await NewSeededServicesAsync(connectionString);
        await DisableAsync(connectionString, "staff@demo.com");

        SignInResult result = await LoginAsync(services, "staff@demo.com", "Wrong1234");

        result.Succeeded.ShouldBeFalse();
        result.IsNotAllowed.ShouldBeFalse();
    }

    [Fact]
    public async Task LoginAsync_ShouldLockTheAccount_WhenThePasswordIsWrongFiveTimes()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = await NewSeededServicesAsync(connectionString);

        for (int attempt = 0; attempt < 5; attempt++)
        {
            await LoginAsync(services, "staff@demo.com", "Wrong1234");
        }

        SignInResult result = await LoginAsync(services, "staff@demo.com", Password);
        result.IsLockedOut.ShouldBeTrue();
    }

    private async Task DisableAsync(string connectionString, string email)
    {
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        ApplicationUser user = await context.Users.SingleAsync(u => u.Email == email);
        user.IsActive = false;
        await context.SaveChangesAsync();
    }

    private static async Task<ServiceProvider> NewSeededServicesAsync(string connectionString)
    {
        ServiceProvider services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Seed:DemoPassword"] = Password })
                .Build())
            .AddDbContext<AdminDbContext>(options => options.UseNpgsql(connectionString))
            .AddAdminIdentity()
            .AddScoped<IAccountService, AccountService>()
            .BuildServiceProvider();

        await IdentitySeeder.SeedRolesAsync(services);
        await IdentitySeeder.SeedDemoUsersAsync(services);
        return services;
    }

    private static AsyncServiceScope NewRequestScope(ServiceProvider services, out HttpContext httpContext)
    {
        AsyncServiceScope scope = services.CreateAsyncScope();
        httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;
        return scope;
    }

    private static async Task<SignInResult> LoginAsync(ServiceProvider services, string email, string password)
    {
        await using AsyncServiceScope scope = NewRequestScope(services, out _);
        return await scope.ServiceProvider.GetRequiredService<IAccountService>()
            .LoginAsync(new LoginViewModel { Email = email, Password = password });
    }
}
