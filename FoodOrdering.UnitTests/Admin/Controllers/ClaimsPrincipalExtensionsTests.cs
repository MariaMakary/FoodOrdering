using System.Security.Claims;
using Admin.Web.Controllers;
using Admin.Web.Models.Identity;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Controllers;

public class ClaimsPrincipalExtensionsTests
{
    [Theory]
    [InlineData(AdminRoles.Admin)]
    [InlineData(AdminRoles.Staff)]
    [InlineData(AdminRoles.Manager)]
    public void GetRoleName_ShouldReturnTheUsersRole(string role)
    {
        ClaimsPrincipal user = SignedIn(new Claim(ClaimTypes.Role, role));

        user.GetRoleName().ShouldBe(role);
    }

    [Fact]
    public void GetRoleName_ShouldReturnEmpty_WhenTheUserHasNoAdminRole()
    {
        ClaimsPrincipal user = SignedIn(new Claim(ClaimTypes.Role, "Customer"));

        user.GetRoleName().ShouldBeEmpty();
    }

    [Fact]
    public void GetDisplayName_ShouldReturnTheFullName_WhenTheNameClaimsExist()
    {
        ClaimsPrincipal user = SignedIn(new Claim(ClaimTypes.GivenName, "Rana"), new Claim(ClaimTypes.Surname, "Khoury"));

        user.GetDisplayName().ShouldBe("Rana Khoury");
    }

    [Fact]
    public void GetDisplayName_ShouldReturnTheFirstName_WhenThereIsNoLastName()
    {
        ClaimsPrincipal user = SignedIn(new Claim(ClaimTypes.GivenName, "Rana"));

        user.GetDisplayName().ShouldBe("Rana");
    }

    [Fact]
    public void GetDisplayName_ShouldReturnTheEmail_WhenTheNameClaimsAreMissing()
    {
        ClaimsPrincipal user = SignedIn();

        user.GetDisplayName().ShouldBe("staff@demo.com");
    }

    [Fact]
    public void GetFirstName_ShouldReturnTheGivenName()
    {
        ClaimsPrincipal user = SignedIn(new Claim(ClaimTypes.GivenName, "Rana"), new Claim(ClaimTypes.Surname, "Khoury"));

        user.GetFirstName().ShouldBe("Rana");
    }

    [Fact]
    public void GetFirstName_ShouldReturnEmpty_WhenThereIsNoGivenName()
    {
        ClaimsPrincipal user = SignedIn();

        user.GetFirstName().ShouldBeEmpty();
    }

    [Fact]
    public void GetInitial_ShouldReturnTheFirstLetterInUpperCase()
    {
        ClaimsPrincipal user = SignedIn(new Claim(ClaimTypes.GivenName, "rana"));

        user.GetInitial().ShouldBe("R");
    }

    [Fact]
    public void GetInitial_ShouldReturnAQuestionMark_WhenTheUserHasNoName()
    {
        ClaimsPrincipal user = new(new ClaimsIdentity());

        user.GetInitial().ShouldBe("?");
    }

    private static ClaimsPrincipal SignedIn(params Claim[] claims) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "staff@demo.com"), .. claims], "Test"));
}
