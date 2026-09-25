namespace A.Square.InternalSystem.Identity.Application.Ports;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}

public interface ISecureTokenGenerator
{
    string Generate();
    string Hash(string token);
}

public interface ISessionTokenProvider
{
    (string Token, string TokenHash) Create();
    string Hash(string token);
}

public interface IMfaSecretProtector
{
    string Protect(byte[] secret);
    byte[] Unprotect(string protectedSecret);
}

public interface ITotpProvider
{
    byte[] CreateSecret();
    string FormatSecret(byte[] secret);
    bool Verify(byte[] secret, string code, DateTimeOffset now);
}

public interface IMachineClientSecretHasher
{
    string Hash(string secret);
    bool AreEqual(string leftHash, string rightHash);
}

public interface IWorkerSecretHasher
{
    string Hash(string secret);
    bool AreEqual(string leftHash, string rightHash);
}

public sealed record MfaPendingProofPayload(Guid EmployeeId, Guid ProofId, DateTimeOffset ExpiresAt);

public sealed record HumanAccessPayload(
    Guid EmployeeId,
    string JwtId,
    DateTimeOffset ExpiresAt);

/// <summary>
/// The MFA-login proof is an opaque random value remembered by Identity, not a signed token: only Identity ever checks
/// it, so it looks the value up instead of proving it cryptographically.
/// </summary>
public interface IMfaPendingProofIssuer
{
    /// <summary>Stages a new proof (and retires the employee's outstanding ones). The caller saves the unit of work.</summary>
    Task<string> IssueAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken);
}

public interface IMfaPendingProofValidator
{
    /// <summary>Checks the proof without consuming it: unknown or already used is Unauthorized, past expiry is Expired.</summary>
    Task<IdentityResult<MfaPendingProofPayload>> ValidateAsync(
        string token,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    /// <summary>Atomically marks the proof used. False when another request already consumed it or it expired.</summary>
    Task<bool> ConsumeAsync(Guid proofId, DateTimeOffset now, CancellationToken cancellationToken);
}

public interface IHumanAccessTokenIssuer
{
    string Issue(Guid employeeId, DateTimeOffset now);
}

public interface IHumanAccessTokenValidator
{
    IdentityResult<HumanAccessPayload> Validate(string token, DateTimeOffset now);
}

public sealed record SignedProofPayload(
    Guid EmployeeId,
    string JwtId,
    string Purpose,
    Guid? ActivationId,
    Guid? PasswordResetId = null);

public interface ISignedProofIssuer
{
    string IssueEmployeeActivation(Guid employeeId, Guid activationId, DateTimeOffset now);
    string IssuePasswordReset(Guid employeeId, Guid passwordResetId, DateTimeOffset now);
    string IssueMfaEnrollment(Guid employeeId, DateTimeOffset now);
}

public interface ISignedProofValidator
{
    IdentityResult<SignedProofPayload> ValidateEmployeeActivation(string token, DateTimeOffset now);
    IdentityResult<SignedProofPayload> ValidatePasswordReset(string token, DateTimeOffset now);
    IdentityResult<SignedProofPayload> ValidateMfaEnrollment(string token, DateTimeOffset now);
}

public interface IActivationUrlBuilder
{
    string Build(string rawToken);
}

public interface IActivationEmailSender
{
    Task SendAsync(string toEmail, string activationUrl, TimeSpan lifetime, CancellationToken cancellationToken);
}

public interface IPasswordResetUrlBuilder
{
    string Build(string rawToken);
}

public interface IPasswordResetEmailSender
{
    Task SendAsync(string toEmail, string resetUrl, TimeSpan lifetime, CancellationToken cancellationToken);
}

public interface IIdentityTransaction
{
    Task<T> ExecuteAsync<T>(
        Func<CancellationToken, Task<(bool Commit, T Result)>> action,
        CancellationToken cancellationToken);
}
