using System.Security.Claims;
using Admin.Web.Models.Identity;
using Admin.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class AdminClaimsPrincipalFactoryTests
{
    private readonly IUserStore<ApplicationUser> _userStore = Substitute.For<IUserStore<ApplicationUser>>();
    private readonly AdminClaimsPrincipalFactory _factory;

    public AdminClaimsPrincipalFactoryTests()
    {
        _userStore.GetUserIdAsync(Arg.Any<ApplicationUser>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<ApplicationUser>().Id.ToString());
        _userStore.GetUserNameAsync(Arg.Any<ApplicationUser>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<ApplicationUser>().UserName);

        IOptions<IdentityOptions> options = Microsoft.Extensions.Options.Options.Create(new IdentityOptions());
        UserManager<ApplicationUser> users = new(_userStore, options, null!, [], [], null!, null!, null!,
            NullLogger<UserManager<ApplicationUser>>.Instance);
        RoleManager<ApplicationRole> roles = new(Substitute.For<IRoleStore<ApplicationRole>>(), [], null!, null!,
            NullLogger<RoleManager<ApplicationRole>>.Instance);

        _factory = new AdminClaimsPrincipalFactory(users, roles, options);
    }

    [Fact]
    public async Task CreateAsync_ShouldAddTheFirstAndLastName()
    {
        ClaimsPrincipal principal = await _factory.CreateAsync(NewUser("Rana", "Khoury"));

        principal.FindFirstValue(ClaimTypes.GivenName).ShouldBe("Rana");
        principal.FindFirstValue(ClaimTypes.Surname).ShouldBe("Khoury");
        principal.FindFirstValue(ClaimTypes.Name).ShouldBe("staff@demo.com");
    }

    [Fact]
    public async Task CreateAsync_ShouldLeaveOutTheNameClaims_WhenTheNamesAreEmpty()
    {
        ClaimsPrincipal principal = await _factory.CreateAsync(NewUser(string.Empty, " "));

        principal.HasClaim(c => c.Type == ClaimTypes.GivenName).ShouldBeFalse();
        principal.HasClaim(c => c.Type == ClaimTypes.Surname).ShouldBeFalse();
    }

    private static ApplicationUser NewUser(string firstName, string lastName) => new()
    {
        Id = Guid.NewGuid(),
        UserName = "staff@demo.com",
        Email = "staff@demo.com",
        FirstName = firstName,
        LastName = lastName
    };
}
