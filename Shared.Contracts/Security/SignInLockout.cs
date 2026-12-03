namespace Shared.Contracts.Security;

public static class SignInLockout
{
    public const int MaxFailedAttempts = 5;
    public const int Minutes = 5;

    public static readonly TimeSpan Duration = TimeSpan.FromMinutes(Minutes);

    public static readonly string Message = $"Too many failed attempts. Try again in {Minutes} minutes.";
}
