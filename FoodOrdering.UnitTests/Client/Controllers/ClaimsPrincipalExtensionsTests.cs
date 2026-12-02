using System.Security.Claims;
using Client.Web.Controllers;
using Shouldly;

namespace FoodOrdering.UnitTests.Client.Controllers;

public class ClaimsPrincipalExtensionsTests
{
    [Fact]
    public void GetFirstName_ShouldReturnTheGivenName_WhenTheClaimExists()
    {
        ClaimsPrincipal user = SignedIn(new Claim(ClaimTypes.GivenName, "Joy"));

        user.GetFirstName().ShouldBe("Joy");
    }

    [Fact]
    public void GetFirstName_ShouldReturnThePartBeforeTheAt_WhenThereIsNoGivenName()
    {
        ClaimsPrincipal user = SignedIn();

        user.GetFirstName().ShouldBe("sara.k");
    }

    [Fact]
    public void GetFirstName_ShouldReturnThePartBeforeTheAt_WhenTheGivenNameIsBlank()
    {
        ClaimsPrincipal user = SignedIn(new Claim(ClaimTypes.GivenName, " "));

        user.GetFirstName().ShouldBe("sara.k");
    }

    [Fact]
    public void GetInitial_ShouldReturnTheFirstLetterInUpperCase()
    {
        ClaimsPrincipal user = SignedIn(new Claim(ClaimTypes.GivenName, "joy"));

        user.GetInitial().ShouldBe("J");
    }

    [Fact]
    public void GetInitial_ShouldReturnAQuestionMark_WhenTheUserHasNoName()
    {
        ClaimsPrincipal user = new(new ClaimsIdentity());

        user.GetInitial().ShouldBe("?");
    }

    private static ClaimsPrincipal SignedIn(params Claim[] claims) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "sara.k@example.com"), .. claims], "Test"));
}
