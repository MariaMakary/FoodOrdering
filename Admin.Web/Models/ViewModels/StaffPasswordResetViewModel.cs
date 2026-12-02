namespace Admin.Web.Models.ViewModels;

public class StaffPasswordResetViewModel
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string TemporaryPassword { get; init; } = string.Empty;
}
