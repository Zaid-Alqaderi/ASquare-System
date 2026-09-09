namespace A.Square.InternalSystem.Identity.Application;

public static class IdentityDurations
{
    public static readonly TimeSpan Activation = TimeSpan.FromDays(7);
    public static readonly TimeSpan PasswordReset = TimeSpan.FromHours(1);
    public static readonly TimeSpan Session = TimeSpan.FromDays(14);
    public static readonly TimeSpan MfaEnrollment = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan MfaChallenge = TimeSpan.FromMinutes(5);
}
