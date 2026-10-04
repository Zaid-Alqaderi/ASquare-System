using A.Square.InternalSystem.Identity.Domain.Activation;
using A.Square.InternalSystem.Identity.Domain.Mfa;
using A.Square.InternalSystem.Identity.Domain.PasswordReset;

namespace A.Square.InternalSystem.Identity.Application.Ports;

public interface IEmployeeActivationStore
{
    Task AddAsync(EmployeeActivation activation, CancellationToken cancellationToken);
    Task<EmployeeActivation?> GetByIdAsync(Guid activationId, CancellationToken cancellationToken);
    Task<EmployeeActivation?> GetActiveByTokenHashAsync(string tokenHash, DateTimeOffset now, CancellationToken cancellationToken);
    Task InvalidateOutstandingAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<DateTimeOffset?> GetLatestCreatedAtAsync(Guid employeeId, CancellationToken cancellationToken);
    Task<int> ConsumeIfActiveAsync(Guid activationId, DateTimeOffset now, CancellationToken cancellationToken);
}

public interface IMfaEnrollmentTokenStore
{
    Task AddAsync(MfaEnrollmentToken token, CancellationToken cancellationToken);
    Task<MfaEnrollmentToken?> GetActiveByTokenHashAsync(string tokenHash, DateTimeOffset now, CancellationToken cancellationToken);
    Task InvalidateOutstandingAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<int> ConsumeOutstandingIfActiveAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken);
}

public interface IMfaPendingProofTokenStore
{
    Task AddAsync(MfaPendingProofToken token, CancellationToken cancellationToken);
    Task<MfaPendingProofToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);
    Task InvalidateOutstandingAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<int> ConsumeIfActiveAsync(Guid proofId, DateTimeOffset now, CancellationToken cancellationToken);
}

public interface IPasswordResetTokenStore
{
    Task AddAsync(PasswordResetToken token, CancellationToken cancellationToken);
    Task<PasswordResetToken?> GetByIdAsync(Guid passwordResetId, CancellationToken cancellationToken);
    Task<PasswordResetToken?> GetActiveByTokenHashAsync(string tokenHash, DateTimeOffset now, CancellationToken cancellationToken);
    Task InvalidateOutstandingAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<int> ConsumeIfActiveAsync(Guid passwordResetId, DateTimeOffset now, CancellationToken cancellationToken);
}

public interface IMfaStore
{
    Task AddEnrollmentAsync(MfaEnrollment enrollment, CancellationToken cancellationToken);
    Task<MfaEnrollment?> GetEnrollmentByIdAsync(Guid enrollmentId, CancellationToken cancellationToken);
    Task AddMethodAsync(MfaMethod method, CancellationToken cancellationToken);
    Task<MfaMethod?> GetVerifiedMethodAsync(Guid employeeId, CancellationToken cancellationToken);
    Task AddChallengeAsync(MfaChallenge challenge, CancellationToken cancellationToken);
    Task<MfaChallenge?> GetChallengeByIdAsync(Guid challengeId, CancellationToken cancellationToken);
    Task<MfaChallenge?> GetActiveEnrollmentChallengeByEmployeeIdAsync(
        Guid employeeId,
        DateTimeOffset now,
        CancellationToken cancellationToken);
    Task<int> CompleteOtherOutstandingEnrollmentChallengesAsync(
        Guid employeeId,
        Guid keepChallengeId,
        DateTimeOffset now,
        CancellationToken cancellationToken);
    Task AddRecoveryCodesAsync(IReadOnlyList<RecoveryCode> codes, CancellationToken cancellationToken);
    Task<IReadOnlyList<RecoveryCode>> ListUnusedRecoveryCodesAsync(Guid employeeId, CancellationToken cancellationToken);
    Task DisableMethodsAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken);
    Task InvalidateUnusedRecoveryCodesAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken);
}
