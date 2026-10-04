namespace A.Square.InternalSystem.Identity.Application;

public static class IdentityProofs
{
    public const string Issuer = MfaPendingProof.Issuer;
    public const string PurposeClaim = MfaPendingProof.PurposeClaim;
    public const string ActivationIdClaim = "activation_id";
    public const string PasswordResetIdClaim = "password_reset_id";

    public const string EmployeeActivationPurpose = "employee_activation";
    public const string EmployeeActivationAudience = "identity-backend";

    public const string PasswordResetPurpose = "password_reset";
    public const string PasswordResetAudience = "identity-backend";

    public const string MfaEnrollmentPurpose = "mfa_enrollment";
    public const string MfaEnrollmentAudience = "mfa-worker";

    public const string HumanAccessPurpose = "human_access";
    public const string HumanAccessAudience = "internal-host";

    /// <summary>A human access token limited to the CMS routes (<c>/api/v1/cms</c>); useless everywhere else.</summary>
    public const string CmsAccessPurpose = "cms_access";
    public const string CmsAccessAudience = "internal-host-cms";
}
