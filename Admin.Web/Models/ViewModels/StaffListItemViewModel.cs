namespace Admin.Web.Models.ViewModels;

public class StaffListItemViewModel
{
    public Guid Id { get; init; }
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public bool IsCurrentUser { get; init; }

    public string FullName => StaffNames.FullName(FirstName, LastName, Email);

    public string Initial => StaffNames.Initial(FullName);
}
