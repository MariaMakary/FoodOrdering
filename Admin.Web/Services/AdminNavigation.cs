using System.Security.Claims;
using Admin.Web.Models.Identity;

namespace Admin.Web.Services;

public sealed record AdminNavLink(
    string Label,
    string Controller,
    string Action,
    string? Policy,
    string Icon,
    IReadOnlyList<string> CurrentActions,
    bool ShowsPendingCount = false);

public sealed record AdminNavGroup(string Label, IReadOnlyList<AdminNavLink> Links);

public static class AdminNavigation
{
    public static readonly AdminNavLink Dashboard =
        new("Dashboard", "Dashboard", "Index", null, "dashboard", []);

    public static readonly AdminNavLink LiveOrders =
        new("Live orders", "Orders", "Board", AdminPolicies.CanManageOrders, "live-orders", ["Board"], ShowsPendingCount: true);

    public static readonly AdminNavLink OrderHistory =
        new("Order history", "Orders", "Index", null, "history", ["Index", "Details"]);

    public static readonly AdminNavLink Menu =
        new("Menu", "MenuItems", "Index", AdminPolicies.CanManageOrders, "menu", []);

    public static readonly AdminNavLink Categories =
        new("Categories", "Categories", "Index", AdminPolicies.AdminOnly, "categories", []);

    public static readonly AdminNavLink Ratings =
        new("Ratings", "Ratings", "Index", AdminPolicies.CanViewReports, "ratings", []);

    public static readonly AdminNavLink Reports =
        new("Reports", "Reports", "Index", AdminPolicies.CanViewReports, "reports", []);

    public static readonly AdminNavLink Staff =
        new("Staff", "Staff", "Index", AdminPolicies.AdminOnly, "staff", []);

    public static readonly AdminNavLink Messages =
        new("Messages", "Messages", "Index", AdminPolicies.AdminOnly, "messages", []);

    public static readonly IReadOnlyList<AdminNavGroup> Groups =
    [
        new("Service", [Dashboard, LiveOrders, OrderHistory]),
        new("Manage", [Menu, Categories, Ratings, Reports, Staff, Messages])
    ];

    public static IReadOnlyList<string> RolesFor(string? policy) => policy switch
    {
        null => AdminRoles.All,
        AdminPolicies.CanManageOrders => [AdminRoles.Admin, AdminRoles.Staff],
        AdminPolicies.CanViewReports => [AdminRoles.Admin, AdminRoles.Manager],
        AdminPolicies.AdminOnly => [AdminRoles.Admin],
        _ => []
    };

    public static bool Allows(ClaimsPrincipal user, string? policy) => RolesFor(policy).Any(user.IsInRole);

    public static IReadOnlyList<AdminNavGroup> VisibleTo(ClaimsPrincipal user) =>
        Groups
            .Select(group => group with { Links = group.Links.Where(link => Allows(user, link.Policy)).ToList() })
            .Where(group => group.Links.Count > 0)
            .ToList();

    public static bool IsCurrent(AdminNavLink link, string? controller, string? action) =>
        string.Equals(link.Controller, controller, StringComparison.OrdinalIgnoreCase)
        && (link.CurrentActions.Count == 0
            || link.CurrentActions.Any(a => string.Equals(a, action, StringComparison.OrdinalIgnoreCase)));
}
