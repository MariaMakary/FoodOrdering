using System.Security.Claims;
using Admin.Web.Models.Identity;

namespace Admin.Web.Controllers;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetStaffUserId(this ClaimsPrincipal user)
    {
        string? id = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(id, out Guid staffUserId)
            ? staffUserId
            : throw new InvalidOperationException("The signed-in user has no valid id claim.");
    }

    public static string GetRoleName(this ClaimsPrincipal user) =>
        AdminRoles.All.FirstOrDefault(user.IsInRole) ?? string.Empty;

    public static string GetDisplayName(this ClaimsPrincipal user)
    {
        string fullName = $"{user.FindFirstValue(ClaimTypes.GivenName)} {user.FindFirstValue(ClaimTypes.Surname)}".Trim();
        return fullName.Length > 0 ? fullName : user.Identity?.Name ?? string.Empty;
    }

    public static string GetFirstName(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.GivenName)?.Trim() ?? string.Empty;

    public static string GetInitial(this ClaimsPrincipal user)
    {
        string name = user.GetDisplayName();
        return name.Length > 0 ? char.ToUpperInvariant(name[0]).ToString() : "?";
    }
}
