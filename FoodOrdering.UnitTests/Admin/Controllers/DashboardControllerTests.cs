using System.Security.Claims;
using Admin.Web.Controllers;
using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Controllers;

public class DashboardControllerTests
{
    [Fact]
    public async Task Index_ShouldShowTheDashboardForTheUsersRoleAndFirstName()
    {
        IDashboardService dashboard = Substitute.For<IDashboardService>();
        var model = new DashboardViewModel { Greeting = "Good morning, Rana" };
        dashboard.GetDashboardAsync(AdminRoles.Staff, "Rana", Arg.Any<CancellationToken>()).Returns(model);
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, AdminRoles.Staff), new Claim(ClaimTypes.GivenName, "Rana")], "Test"));
        var controller = new DashboardController(dashboard)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } }
        };

        IActionResult result = await controller.Index(CancellationToken.None);

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeSameAs(model);
    }
}
