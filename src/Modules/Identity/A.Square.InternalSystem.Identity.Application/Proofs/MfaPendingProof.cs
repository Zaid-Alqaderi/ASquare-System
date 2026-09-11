namespace A.Square.InternalSystem.Identity.Application;

public static class MfaPendingProof
{
    public const string Issuer = "identity-backend";
    public const string Audience = "mfa-worker";
    public const string Purpose = "mfa-login";
    public const string PurposeClaim = "purpose";
    public const string PrivateKeyConfigurationKey = "MFA_PENDING_PRIVATE_KEY";
    public const string PrivateKeyRelativePath = "keys/mfa-pending-proof-private.pem";
    public const string PublicKeyRelativePath = "keys/mfa-pending-proof-public.pem";
    public static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);
}
