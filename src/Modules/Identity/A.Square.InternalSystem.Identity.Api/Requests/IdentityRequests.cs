namespace A.Square.InternalSystem.Identity.Api.Requests;

public sealed record CreateEmployeeRequest(string Email, string FirstName, string LastName, Guid? DepartmentId);

public sealed record UpdateEmployeeRequest(string FirstName, string LastName, Guid? DepartmentId, string? Email);

public sealed record LoginRequest(string Email, string Password);

public sealed record VerifyCredentialsRequest(string Email, string Password);

public sealed record VerifyCredentialsResponse(string MfaPendingProof);

public sealed record ActivateEmployeeRequest(string Token);

public sealed record SetInitialPasswordRequest(string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record RequestPasswordResetRequest(string Email);

public sealed record ResetPasswordRequest(string Token, string NewPassword);

public sealed record ConfirmMfaRequest(Guid ChallengeId, string Code);

public sealed record DisableMfaRequest(string Password);

public sealed record RefreshSessionRequest(string RefreshToken);

public sealed record AssignRoleRequest(Guid RoleId, Guid? AssignedByEmployeeId);

public sealed record AuthenticateMachineClientRequest(string ClientId, string Secret);

public sealed record RotateMachineClientCredentialRequest(string ClientId);
