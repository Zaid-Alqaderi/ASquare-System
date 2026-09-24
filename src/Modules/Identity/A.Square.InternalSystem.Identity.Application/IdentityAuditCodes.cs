namespace A.Square.InternalSystem.Identity.Application;

/// <summary>Shared Audit codes for Identity security events (<c>shared_audit_events.module_code = Identity</c>).</summary>
public static class IdentityAuditCodes
{
    public const string ModuleCode = "Identity";
    public const string ResourceType = "IdentityCredential";
    public const int SnapshotSchemaVersion = 1;

    public const string SignInSucceeded = "SignInSucceeded";
    public const string SignInFailed = "SignInFailed";
    public const string AccountLockedOut = "AccountLockedOut";
    public const string PasswordChanged = "PasswordChanged";
    public const string PasswordReset = "PasswordReset";
    public const string MfaEnrolled = "MfaEnrolled";
    public const string MfaDisabled = "MfaDisabled";
    public const string RecoveryCodesRegenerated = "RecoveryCodesRegenerated";
    public const string CredentialSuspended = "CredentialSuspended";
    public const string CredentialRestored = "CredentialRestored";

    public static readonly IReadOnlyList<string> All =
    [
        SignInSucceeded,
        SignInFailed,
        AccountLockedOut,
        PasswordChanged,
        PasswordReset,
        MfaEnrolled,
        MfaDisabled,
        RecoveryCodesRegenerated,
        CredentialSuspended,
        CredentialRestored,
    ];

    /// <summary>The only keys an Identity audit snapshot may contain; secrets can never appear.</summary>
    public static readonly IReadOnlyList<string> SnapshotKeys = ["authentication_version", "lockout_level"];
}
