namespace Admin.Web.Models.Identity;

public static class AdminRoles
{
    public const string Admin = "Admin";
    public const string Staff = "Staff";
    public const string Manager = "Manager";

    public static readonly IReadOnlyList<string> All = [Admin, Staff, Manager];
}
