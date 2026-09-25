namespace A.Square.InternalSystem.Identity.Application;

public static class IdentityDurations
{
    public static readonly TimeSpan Activation = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan ActivationResend = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan ActivationProof = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan PasswordReset = TimeSpan.FromHours(1);
    public static readonly TimeSpan PasswordResetProof = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan Session = TimeSpan.FromDays(14);
    public static readonly TimeSpan AbsoluteSessionLifetime = TimeSpan.FromDays(30);
    public static readonly TimeSpan MfaEnrollment = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan MfaChallenge = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan HumanAccess = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan WorkerSecretRotation = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan WorkerSecretOverlap = TimeSpan.FromMinutes(15);
}
