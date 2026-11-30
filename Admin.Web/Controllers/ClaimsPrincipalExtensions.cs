using System.Security.Claims;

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
}
