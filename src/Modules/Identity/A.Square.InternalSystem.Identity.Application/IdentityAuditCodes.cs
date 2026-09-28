namespace A.Square.InternalSystem.Identity.Application;

/// <summary>Shared Audit codes for Identity security events (<c>shared_audit_events.module_code = Identity</c>).</summary>
public static class IdentityAuditCodes
{
    public const string ModuleCode = "Identity";
    public const string ResourceType = "IdentityCredential";
    public const string WorkerResourceType = "IdentityWorker";
    public const string MachineClientCredentialResourceType = "IdentityMachineClientCredential";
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
    public const string WorkerSecretRotated = "WorkerSecretRotated";
    public const string MachineClientCredentialRotated = "MachineClientCredentialRotated";
    public const string MachineClientCredentialRevoked = "MachineClientCredentialRevoked";
    public const string SessionFamilyRevoked = "SessionFamilyRevoked";

    /// <summary>
    /// Secret Management "Internal / Workers" tab: an employee rotated one of the fixed set of worker secrets
    /// (identity-worker, mfa-worker, machine-identity-worker) from the admin UI. Distinct from
    /// <see cref="WorkerSecretRotated"/>, which is the worker rotating its own secret via <c>internal-api/v1/workers/rotate</c>.
    /// </summary>
    public const string WorkerSecretAdminRotated = "WorkerSecretAdminRotated";

    /// <summary>Secret Management "Internal / Workers" tab: an employee disabled a worker's secret (a terminal action).</summary>
    public const string WorkerDisabled = "WorkerDisabled";

    /// <summary>Secret Management: a new credential identity (API Key / Internal-Worker / Website) was created.</summary>
    public const string MachineClientCredentialCreated = "MachineClientCredentialCreated";

    /// <summary>
    /// Secret Management: the plaintext secret was shown to the caller. Fires at the same moment as Created or
    /// Rotated — the only two moments a secret is ever visible — since credentials are stored as a one-way hash and
    /// cannot be revealed again afterward.
    /// </summary>
    public const string MachineClientCredentialRevealed = "MachineClientCredentialRevealed";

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
        WorkerSecretRotated,
        MachineClientCredentialRotated,
        MachineClientCredentialRevoked,
        SessionFamilyRevoked,
        MachineClientCredentialCreated,
        MachineClientCredentialRevealed,
        WorkerSecretAdminRotated,
        WorkerDisabled,
    ];

    /// <summary>Actions performed by a worker or machine client rather than an employee.</summary>
    public static readonly IReadOnlyList<string> ServiceActions =
        [WorkerSecretRotated, MachineClientCredentialRotated, MachineClientCredentialRevoked];

    /// <summary>
    /// Secret Management: an employee acts on a machine-client credential (not their own IdentityCredential), the
    /// same shape as <see cref="AdministrativeActions"/> but against <see cref="MachineClientCredentialResourceType"/>
    /// instead of another employee.
    /// </summary>
    public static readonly IReadOnlyList<string> EmployeeManagedCredentialActions =
        [MachineClientCredentialCreated, MachineClientCredentialRevealed];

    /// <summary>
    /// Secret Management "Internal / Workers" tab: an employee acts on a worker's secret. Same idea as
    /// <see cref="EmployeeManagedCredentialActions"/>, but routed to <see cref="WorkerResourceType"/> so it lands in
    /// that worker's audit history regardless of the acting employee.
    /// </summary>
    public static readonly IReadOnlyList<string> EmployeeManagedWorkerActions =
        [WorkerSecretAdminRotated, WorkerDisabled];

    /// <summary>
    /// Actions an administrator performs on another employee's credential. The actor is the administrator and the
    /// resource is the employee acted on; with no acting administrator the employee is both. Every other employee
    /// action has the employee as both actor and resource.
    /// </summary>
    public static readonly IReadOnlyList<string> AdministrativeActions = [CredentialSuspended, CredentialRestored];

    /// <summary>Snapshot key on a refused administrative action: why it was refused.</summary>
    public const string DenialReasonKey = "denial_reason";

    public const string DenialNotAuthorized = "not_authorized";
    public const string DenialSelfAction = "self_action";
    public const string DenialProtectedRole = "protected_role";

    /// <summary>The only values <see cref="DenialReasonKey"/> may carry: a fixed set, never free text.</summary>
    public static readonly IReadOnlyList<string> DenialReasons =
        [DenialNotAuthorized, DenialSelfAction, DenialProtectedRole];

    /// <summary>
    /// The only numeric keys an Identity audit snapshot may contain; secrets can never appear. The one other key,
    /// <see cref="DenialReasonKey"/>, is allowed only on a refused administrative action.
    /// </summary>
    public static readonly IReadOnlyList<string> SnapshotKeys = ["authentication_version", "lockout_level"];
}
