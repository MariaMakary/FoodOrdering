using System.Security.Claims;
using Admin.Web;
using Admin.Web.Models.Identity;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class AdminNavigationTests
{
    [Fact]
    public void VisibleTo_ShouldShowEveryLink_WhenTheUserIsAnAdmin()
    {
        IReadOnlyList<AdminNavGroup> groups = AdminNavigation.VisibleTo(SignedInAs(AdminRoles.Admin));

        LabelsOf(groups).ShouldBe(["Dashboard", "Live orders", "Order history", "Menu", "Categories", "Ratings", "Reports", "Staff", "Messages"]);
        groups.Select(g => g.Label).ShouldBe(["Service", "Manage"]);
    }

    [Fact]
    public void VisibleTo_ShouldShowTheOrderLinksAndMenu_WhenTheUserIsStaff()
    {
        IReadOnlyList<AdminNavGroup> groups = AdminNavigation.VisibleTo(SignedInAs(AdminRoles.Staff));

        LabelsOf(groups).ShouldBe(["Dashboard", "Live orders", "Order history", "Menu"]);
    }

    [Fact]
    public void VisibleTo_ShouldShowRatingsAndReportsButNoLiveOrders_WhenTheUserIsAManager()
    {
        IReadOnlyList<AdminNavGroup> groups = AdminNavigation.VisibleTo(SignedInAs(AdminRoles.Manager));

        LabelsOf(groups).ShouldBe(["Dashboard", "Order history", "Ratings", "Reports"]);
    }

    [Fact]
    public void VisibleTo_ShouldHideAGroup_WhenTheUserHasNoLinksInIt()
    {
        IReadOnlyList<AdminNavGroup> groups = AdminNavigation.VisibleTo(SignedInAs("Customer"));

        groups.ShouldBeEmpty();
    }

    [Fact]
    public void Groups_ShouldShowThePendingCountOnlyOnLiveOrders()
    {
        AdminNavigation.Groups.SelectMany(g => g.Links).Where(l => l.ShowsPendingCount)
            .ShouldHaveSingleItem().ShouldBe(AdminNavigation.LiveOrders);
    }

    [Theory]
    [InlineData(AdminPolicies.CanManageOrders)]
    [InlineData(AdminPolicies.CanViewReports)]
    [InlineData(AdminPolicies.AdminOnly)]
    public async Task RolesFor_ShouldMatchTheRegisteredPolicy(string policy)
    {
        using ServiceProvider services = new ServiceCollection().AddLogging().AddAdminIdentity().BuildServiceProvider();
        IAuthorizationService authorization = services.GetRequiredService<IAuthorizationService>();

        foreach (string role in AdminRoles.All)
        {
            bool allowed = (await authorization.AuthorizeAsync(SignedInAs(role), policy)).Succeeded;
            AdminNavigation.RolesFor(policy).Contains(role).ShouldBe(allowed, role);
        }
    }

    [Fact]
    public void RolesFor_ShouldAllowEveryStaffRole_WhenTheLinkHasNoPolicy()
    {
        AdminNavigation.RolesFor(null).ShouldBe(AdminRoles.All);
    }

    [Fact]
    public void Allows_ShouldLetStaffOpenThePassButNotAManager()
    {
        AdminNavigation.Allows(SignedInAs(AdminRoles.Staff), AdminPolicies.CanManageOrders).ShouldBeTrue();
        AdminNavigation.Allows(SignedInAs(AdminRoles.Manager), AdminPolicies.CanManageOrders).ShouldBeFalse();
    }

    [Theory]
    [InlineData("Orders", "Board", true)]
    [InlineData("orders", "board", true)]
    [InlineData("Orders", "Index", false)]
    [InlineData("Dashboard", "Board", false)]
    public void IsCurrent_ShouldMatchLiveOrdersOnlyOnTheBoard(string controller, string action, bool expected)
    {
        AdminNavigation.IsCurrent(AdminNavigation.LiveOrders, controller, action).ShouldBe(expected);
    }

    [Theory]
    [InlineData("Index", true)]
    [InlineData("Details", true)]
    [InlineData("Board", false)]
    public void IsCurrent_ShouldMatchOrderHistoryOnTheListAndDetails(string action, bool expected)
    {
        AdminNavigation.IsCurrent(AdminNavigation.OrderHistory, "Orders", action).ShouldBe(expected);
    }

    [Fact]
    public void IsCurrent_ShouldMatchEveryAction_WhenTheLinkListsNoActions()
    {
        AdminNavigation.IsCurrent(AdminNavigation.Menu, "MenuItems", "Edit").ShouldBeTrue();
    }

    [Fact]
    public void Groups_ShouldUseOnlyIconsThatExistInTheSprite()
    {
        string sprite = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "icons.svg"));

        foreach (AdminNavLink link in AdminNavigation.Groups.SelectMany(g => g.Links))
        {
            sprite.ShouldContain($"id=\"icon-{link.Icon}\"", customMessage: link.Label);
        }
    }

    private static string[] LabelsOf(IReadOnlyList<AdminNavGroup> groups) =>
        groups.SelectMany(g => g.Links).Select(l => l.Label).ToArray();

    private static ClaimsPrincipal SignedInAs(string role) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "someone@demo.com"), new Claim(ClaimTypes.Role, role)], "Test"));
}
