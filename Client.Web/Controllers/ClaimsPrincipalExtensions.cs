using System.Security.Claims;

namespace Client.Web.Controllers;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetCustomerId(this ClaimsPrincipal user)
    {
        string? id = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(id, out Guid customerId)
            ? customerId
            : throw new InvalidOperationException("The signed-in user has no valid id claim.");
    }

    public static string GetFirstName(this ClaimsPrincipal user)
    {
        string? firstName = user.FindFirstValue(ClaimTypes.GivenName)?.Trim();
        if (!string.IsNullOrEmpty(firstName))
        {
            return firstName;
        }

        string userName = user.Identity?.Name ?? string.Empty;
        int at = userName.IndexOf('@');
        return at > 0 ? userName[..at] : userName;
    }

    public static string GetInitial(this ClaimsPrincipal user)
    {
        string name = user.GetFirstName();
        return name.Length > 0 ? char.ToUpperInvariant(name[0]).ToString() : "?";
    }
}
