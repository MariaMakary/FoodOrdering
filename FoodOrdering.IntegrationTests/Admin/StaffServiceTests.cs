using System.Security.Claims;
using Admin.Web;
using Admin.Web.Data;
using Admin.Web.Models.Entities;
using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(PostgresCollection.Name)]
public class StaffServiceTests(PostgresFixture postgres)
{
    private const string Password = "Manager123";

    [Fact]
    public async Task CreateAsync_ShouldLetTheNewStaffMemberLogInWithTheRightRole()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = await NewServicesAsync(connectionString);

        ServiceResult<Guid> created = await InScopeAsync(services, s => s.GetRequiredService<IStaffService>().CreateAsync(NewForm("rana@demo.com", AdminRoles.Manager)));

        created.Succeeded.ShouldBeTrue();
        (await LoginAsync(services, "rana@demo.com", Password)).Succeeded.ShouldBeTrue();
        ClaimsPrincipal principal = await PrincipalAsync(services, created.Value);
        IAuthorizationService authorization = services.GetRequiredService<IAuthorizationService>();
        (await authorization.AuthorizeAsync(principal, AdminPolicies.CanViewReports)).Succeeded.ShouldBeTrue();
        (await authorization.AuthorizeAsync(principal, AdminPolicies.AdminOnly)).Succeeded.ShouldBeFalse();
    }

    [Fact]
    public async Task CreateAsync_ShouldRefuse_WhenTheEmailIsAlreadyUsed()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = await NewServicesAsync(connectionString);
        await InScopeAsync(services, s => s.GetRequiredService<IStaffService>().CreateAsync(NewForm("rana@demo.com", AdminRoles.Staff)));

        ServiceResult<Guid> second = await InScopeAsync(services, s => s.GetRequiredService<IStaffService>().CreateAsync(NewForm("RANA@demo.com", AdminRoles.Staff)));

        second.Error.ShouldBe(StaffErrors.EmailTaken);
    }

    [Fact]
    public async Task UpdateAsync_ShouldLeaveExactlyOneRole_WhenTheRoleChanges()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = await NewServicesAsync(connectionString);
        Guid id = (await InScopeAsync(services, s => s.GetRequiredService<IStaffService>().CreateAsync(NewForm("rana@demo.com", AdminRoles.Staff)))).Value;
        StaffFormViewModel form = NewForm("rana@demo.com", AdminRoles.Manager);
        form.Id = id;

        ServiceResult result = await InScopeAsync(services, s => s.GetRequiredService<IStaffService>().UpdateAsync(form, Guid.NewGuid()));

        result.Succeeded.ShouldBeTrue();
        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        List<string?> roles = await check.UserRoles.Where(ur => ur.UserId == id)
            .Join(check.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name).ToListAsync();
        roles.ShouldBe([AdminRoles.Manager]);
    }

    [Fact]
    public async Task UpdateAsync_ShouldStopTheLoginAndChangeTheSecurityStamp_WhenTheAccountIsDisabled()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = await NewServicesAsync(connectionString);
        Guid id = (await InScopeAsync(services, s => s.GetRequiredService<IStaffService>().CreateAsync(NewForm("rana@demo.com", AdminRoles.Staff)))).Value;
        string stampBefore = await StampAsync(connectionString, id);
        StaffFormViewModel form = NewForm("rana@demo.com", AdminRoles.Staff);
        form.Id = id;
        form.IsActive = false;

        (await InScopeAsync(services, s => s.GetRequiredService<IStaffService>().UpdateAsync(form, Guid.NewGuid()))).Succeeded.ShouldBeTrue();

        (await LoginAsync(services, "rana@demo.com", Password)).IsNotAllowed.ShouldBeTrue();
        (await StampAsync(connectionString, id)).ShouldNotBe(stampBefore);
    }

    [Fact]
    public async Task ResetPasswordAsync_ShouldLetTheTemporaryPasswordInAndKeepTheOldOneOut()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = await NewServicesAsync(connectionString);
        Guid id = (await InScopeAsync(services, s => s.GetRequiredService<IStaffService>().CreateAsync(NewForm("rana@demo.com", AdminRoles.Staff)))).Value;

        ServiceResult<StaffPasswordResetViewModel> reset = await InScopeAsync(services, s => s.GetRequiredService<IStaffService>().ResetPasswordAsync(id));

        reset.Succeeded.ShouldBeTrue();
        string temporary = reset.Value!.TemporaryPassword;
        temporary.Length.ShouldBe(12);
        (await LoginAsync(services, "rana@demo.com", temporary)).Succeeded.ShouldBeTrue();
        (await LoginAsync(services, "rana@demo.com", Password)).Succeeded.ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteAsync_ShouldKeepTheOrderHistoryRowsWithoutTheName()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = await NewServicesAsync(connectionString);
        Guid id = (await InScopeAsync(services, s => s.GetRequiredService<IStaffService>().CreateAsync(NewForm("rana@demo.com", AdminRoles.Staff)))).Value;
        Guid historyId = Guid.NewGuid();
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            Order order = await AdminOrderSeed.AddOrderAsync(seed, OrderStatus.Placed);
            seed.OrderStatusHistory.Add(new OrderStatusHistory
            {
                Id = historyId,
                OrderId = order.Id,
                Status = OrderStatus.Accepted,
                ChangedAt = AdminOrderSeed.PlacedAt.AddMinutes(2),
                ChangedByUserId = id
            });
            await seed.SaveChangesAsync();
        }

        (await InScopeAsync(services, s => s.GetRequiredService<IStaffService>().DeleteAsync(id, Guid.NewGuid()))).Succeeded.ShouldBeTrue();

        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        (await check.Users.AnyAsync(u => u.Id == id)).ShouldBeFalse();
        (await check.OrderStatusHistory.SingleAsync(h => h.Id == historyId)).ChangedByUserId.ShouldBeNull();
    }

    private async Task<string> StampAsync(string connectionString, Guid id)
    {
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        return (await context.Users.SingleAsync(u => u.Id == id)).SecurityStamp!;
    }

    private static StaffFormViewModel NewForm(string email, string role) => new()
    {
        FirstName = "Rana",
        LastName = "Khoury",
        Email = email,
        Phone = "+961 71 999 888",
        Role = role,
        IsActive = true,
        Password = Password
    };

    private static async Task<ServiceProvider> NewServicesAsync(string connectionString)
    {
        ServiceProvider services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddDbContext<AdminDbContext>(options => options.UseNpgsql(connectionString))
            .AddAdminIdentity()
            .AddScoped<IAccountService, AccountService>()
            .AddScoped<IStaffService, StaffService>()
            .BuildServiceProvider();

        await IdentitySeeder.SeedRolesAsync(services);
        return services;
    }

    private static async Task<T> InScopeAsync<T>(ServiceProvider services, Func<IServiceProvider, Task<T>> action)
    {
        await using AsyncServiceScope scope = NewRequestScope(services);
        return await action(scope.ServiceProvider);
    }

    private static async Task<SignInResult> LoginAsync(ServiceProvider services, string email, string password) =>
        await InScopeAsync(services, s => s.GetRequiredService<IAccountService>()
            .LoginAsync(new LoginViewModel { Email = email, Password = password }));

    private static async Task<ClaimsPrincipal> PrincipalAsync(ServiceProvider services, Guid id) =>
        await InScopeAsync(services, async s =>
        {
            ApplicationUser user = (await s.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(id.ToString()))!;
            return await s.GetRequiredService<SignInManager<ApplicationUser>>().CreateUserPrincipalAsync(user);
        });

    private static AsyncServiceScope NewRequestScope(ServiceProvider services)
    {
        AsyncServiceScope scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext =
            new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        return scope;
    }
}
