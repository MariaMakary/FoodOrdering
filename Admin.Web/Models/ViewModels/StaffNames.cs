namespace Admin.Web.Models.ViewModels;

public static class StaffNames
{
    public static string FullName(string firstName, string lastName, string email)
    {
        string fullName = $"{firstName.Trim()} {lastName.Trim()}".Trim();
        return fullName.Length > 0 ? fullName : email;
    }

    public static string Initial(string name) =>
        string.IsNullOrWhiteSpace(name) ? "?" : char.ToUpperInvariant(name.TrimStart()[0]).ToString();
}
