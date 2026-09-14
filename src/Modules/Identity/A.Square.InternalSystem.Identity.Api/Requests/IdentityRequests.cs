namespace A.Square.InternalSystem.Identity.Api.Requests;

public sealed record CreateEmployeeRequest(string Email, string FirstName, string LastName, Guid? DepartmentId);

public sealed record UpdateEmployeeRequest(string FirstName, string LastName, Guid? DepartmentId, string? Email);

public sealed record LoginRequest(string Email, string Password);

public sealed record VerifyCredentialsRequest(string Email, string Password);

public sealed record VerifyCredentialsResponse(string MfaPendingProof);

public sealed record ActivateEmployeeRequest(string Token);

public sealed record ValidateActivationRequest(string Token);

public sealed record CompleteActivationRequest(string ActivationProof, string Password);

public sealed record ValidateActivationResponse(string Result, string Email, string ActivationProof);

public sealed record CompleteActivationResponse(string Result, string MfaEnrollmentToken);

public sealed record ValidateMfaEnrollmentRequest(string Token);

public sealed record SetupMfaEnrollmentRequest(string EnrollmentProof);

public sealed record CompleteMfaEnrollmentRequest(string EnrollmentProof, string Code);

public sealed record ValidateMfaEnrollmentResponse(string Result, string EnrollmentProof);

public sealed record SetupMfaEnrollmentResponse(
    string Result,
    Guid EnrollmentId,
    string SharedSecret,
    Guid ChallengeId,
    string OtpauthUrl);

public sealed record CompleteMfaEnrollmentResponse(string Result, IReadOnlyList<string> RecoveryCodes);

public sealed record RotateWorkerSecretResponse(string NewSecret);

public sealed record SetInitialPasswordRequest(string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record RequestPasswordResetRequest(string Email);

public sealed record ValidatePasswordResetRequest(string Token);

public sealed record ResetPasswordRequest(string PasswordResetProof, string NewPassword);

public sealed record ValidatePasswordResetResponse(string Result, string PasswordResetProof);

public sealed record ConfirmMfaRequest(Guid ChallengeId, string Code);

public sealed record CompleteMfaChallengeRequest(string MfaPendingProof, string Code);

public sealed record CompleteMfaChallengeResponse(Guid SessionId, string RefreshToken, string AccessToken);

public sealed record EstablishBrowserSessionRequest(string AccessToken, string RefreshToken);

public sealed record CurrentEmployeeResponse(
    Guid EmployeeId,
    string Email,
    string FirstName,
    string LastName,
    string Status);

public sealed record DisableMfaRequest(string Password);

public sealed record RefreshSessionRequest(string RefreshToken);

public sealed record AssignRoleRequest(Guid RoleId, Guid? AssignedByEmployeeId);

public sealed record RotateMachineClientCredentialRequest(string ClientId);
