namespace Admin.Web.Services;

public static class StaffErrors
{
    public static readonly ServiceError NotFound =
        new(nameof(NotFound), "This staff account doesn't exist.");

    public static readonly ServiceError CannotChangeYourself =
        new(nameof(CannotChangeYourself), "You can't delete, disable or demote your own account. Ask another Admin.");

    public static readonly ServiceError UnknownRole =
        new(nameof(UnknownRole), "Choose Admin, Staff or Manager.");

    public static readonly ServiceError PasswordRequired =
        new(nameof(PasswordRequired), "Give a starting password.");

    public static readonly ServiceError EmailTaken =
        new(nameof(EmailTaken), "Another account already uses this email.");

    public static ServiceError IdentityFailed(IEnumerable<string> descriptions) =>
        new(nameof(IdentityFailed), string.Join(" ", descriptions));
}
