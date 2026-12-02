using System.Security.Claims;
using Client.Web.Models.Identity;
using Client.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace FoodOrdering.UnitTests.Client.Services;

public class ClientClaimsPrincipalFactoryTests
{
    private readonly IUserStore<ApplicationUser> _userStore = Substitute.For<IUserStore<ApplicationUser>>();
    private readonly ClientClaimsPrincipalFactory _factory;

    public ClientClaimsPrincipalFactoryTests()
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

        _factory = new ClientClaimsPrincipalFactory(users, roles, options);
    }

    [Fact]
    public async Task CreateAsync_ShouldAddTheFirstAndLastName()
    {
        ClaimsPrincipal principal = await _factory.CreateAsync(NewUser("Joy", "Ahel"));

        principal.FindFirstValue(ClaimTypes.GivenName).ShouldBe("Joy");
        principal.FindFirstValue(ClaimTypes.Surname).ShouldBe("Ahel");
        principal.FindFirstValue(ClaimTypes.Name).ShouldBe("joy@example.com");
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
        UserName = "joy@example.com",
        Email = "joy@example.com",
        FirstName = firstName,
        LastName = lastName
    };
}
