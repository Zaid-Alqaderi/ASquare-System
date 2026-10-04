namespace A.Square.InternalSystem.Identity.Application;

public static class IdentityErrorCodes
{
    public const string NotFound = "identity_not_found";
    public const string Conflict = "identity_conflict";
    public const string InvalidRequest = "identity_invalid_request";
    public const string InvalidCredentials = "identity_invalid_credentials";
    public const string Unauthorized = "identity_unauthorized";
    public const string Locked = "identity_locked";
    public const string Suspended = "identity_suspended";
    public const string Disabled = "identity_disabled";
    public const string Offboarded = "identity_offboarded";
    public const string Pending = "identity_pending";
    public const string MfaRequired = "identity_mfa_required";
    public const string MfaFailed = "identity_mfa_failed";
    public const string Expired = "identity_expired";
    public const string Revoked = "identity_revoked";
    public const string InvalidActivation = "identity_invalid_activation";
    public const string InvalidPasswordReset = "identity_invalid_password_reset";
    public const string InvalidEnrollment = "identity_invalid_enrollment";
    public const string Forbidden = "identity_forbidden";
}
