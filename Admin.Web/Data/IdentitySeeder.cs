using Admin.Web.Models.Identity;
using Admin.Web.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Admin.Web.Data;

public static class IdentitySeeder
{
    public static readonly IReadOnlyList<DemoUser> DemoUsers =
    [
        new("admin@demo.com", "Admin", AdminRoles.Admin),
        new("staff@demo.com", "Staff", AdminRoles.Staff),
        new("manager@demo.com", "Manager", AdminRoles.Manager)
    ];

    public static async Task SeedRolesAsync(IServiceProvider services)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        RoleManager<ApplicationRole> roles = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        foreach (string role in AdminRoles.All)
        {
            if (await roles.RoleExistsAsync(role))
            {
                continue;
            }

            EnsureSucceeded(await roles.CreateAsync(new ApplicationRole { Name = role }), $"create the {role} role");
        }
    }

    public static async Task SeedDemoUsersAsync(IServiceProvider services)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        string password = scope.ServiceProvider.GetRequiredService<IOptions<SeedOptions>>().Value.DemoPassword;
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                $"{SeedOptions.SectionName}:{nameof(SeedOptions.DemoPassword)} is missing. Set it in appsettings.Development.json.");
        }

        UserManager<ApplicationUser> users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        foreach (DemoUser demo in DemoUsers)
        {
            if (await users.FindByEmailAsync(demo.Email) is not null)
            {
                continue;
            }

            var user = new ApplicationUser
            {
                UserName = demo.Email,
                Email = demo.Email,
                EmailConfirmed = true,
                FirstName = demo.FirstName,
                LastName = "Demo"
            };

            EnsureSucceeded(await users.CreateAsync(user, password), $"create the demo user {demo.Email}");
            EnsureSucceeded(await users.AddToRoleAsync(user, demo.Role), $"add {demo.Email} to the {demo.Role} role");
        }
    }

    private static void EnsureSucceeded(IdentityResult result, string action)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not {action}: {string.Join(", ", result.Errors.Select(e => e.Description))}");
        }
    }

    public sealed record DemoUser(string Email, string FirstName, string Role);
}
