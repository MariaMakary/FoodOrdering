using Microsoft.AspNetCore.Identity;

namespace Client.Web.Models.Identity;

public class ClientIdentityErrorDescriber : IdentityErrorDescriber
{
    public const string EmailTakenMessage = "An account with this email already exists. Log in instead, or use another email.";

    public override IdentityError DuplicateEmail(string email) =>
        new() { Code = nameof(DuplicateEmail), Description = EmailTakenMessage };

    public override IdentityError DuplicateUserName(string userName) =>
        new() { Code = nameof(DuplicateUserName), Description = EmailTakenMessage };
}
