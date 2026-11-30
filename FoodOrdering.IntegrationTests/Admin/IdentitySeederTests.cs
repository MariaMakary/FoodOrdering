using Admin.Web;
using Admin.Web.Data;
using Admin.Web.Models.Identity;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(PostgresCollection.Name)]
public class IdentitySeederTests(PostgresFixture postgres)
{
    [Fact]
    public async Task SeedRolesAsync_ShouldCreateTheThreeRolesOnce_WhenItRunsTwice()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = NewServices(connectionString, "Demo1234");

        await IdentitySeeder.SeedRolesAsync(services);
        await IdentitySeeder.SeedRolesAsync(services);

        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        List<string?> roles = await context.Roles.OrderBy(r => r.Name).Select(r => r.Name).ToListAsync();
        roles.ShouldBe([AdminRoles.Admin, AdminRoles.Manager, AdminRoles.Staff]);
    }

    [Fact]
    public async Task SeedDemoUsersAsync_ShouldCreateOneActiveUserPerRoleOnce_WhenItRunsTwice()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = NewServices(connectionString, "Demo1234");
        await IdentitySeeder.SeedRolesAsync(services);

        await IdentitySeeder.SeedDemoUsersAsync(services);
        await IdentitySeeder.SeedDemoUsersAsync(services);

        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        var usersAndRoles = await context.UserRoles
            .Join(context.Users, ur => ur.UserId, u => u.Id, (ur, u) => new { ur.RoleId, u.Email, u.IsActive })
            .Join(context.Roles, x => x.RoleId, r => r.Id, (x, r) => new { x.Email, x.IsActive, Role = r.Name })
            .OrderBy(x => x.Email)
            .ToListAsync();
        (await context.Users.CountAsync()).ShouldBe(3);
        usersAndRoles.Select(x => (x.Email, x.Role)).ShouldBe(
        [
            ("admin@demo.com", AdminRoles.Admin),
            ("manager@demo.com", AdminRoles.Manager),
            ("staff@demo.com", AdminRoles.Staff)
        ]);
        usersAndRoles.ShouldAllBe(x => x.IsActive);
    }

    [Fact]
    public async Task SeedDemoUsersAsync_ShouldFailWithAClearMessage_WhenTheDemoPasswordIsMissing()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = NewServices(connectionString, demoPassword: null);
        await IdentitySeeder.SeedRolesAsync(services);

        InvalidOperationException error = await Should.ThrowAsync<InvalidOperationException>(
            () => IdentitySeeder.SeedDemoUsersAsync(services));

        error.Message.ShouldBe("Seed:DemoPassword is missing. Set it in appsettings.Development.json.");
    }

    private static ServiceProvider NewServices(string connectionString, string? demoPassword) =>
        new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Seed:DemoPassword"] = demoPassword })
                .Build())
            .AddDbContext<AdminDbContext>(options => options.UseNpgsql(connectionString))
            .AddAdminIdentity()
            .BuildServiceProvider();
}
