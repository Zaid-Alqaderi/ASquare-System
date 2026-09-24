using System.Security.Cryptography;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Identity.Domain.Mfa;

namespace A.Square.InternalSystem.Identity.Application.Mfa.BeginEnrollment;

public sealed record BeginMfaEnrollmentCommand(Guid EmployeeId);

public sealed record BeginMfaEnrollmentResult(Guid EnrollmentId, string SharedSecret, Guid ChallengeId);

public interface IBeginMfaEnrollment
{
    Task<IdentityResult<BeginMfaEnrollmentResult>> ExecuteAsync(
        BeginMfaEnrollmentCommand command,
        CancellationToken cancellationToken);
}

public sealed class BeginMfaEnrollmentHandler(
    IEmployeeDirectory employees,
    IEmployeeCredentialStore credentials,
    IIdentityUnitOfWork unitOfWork,
    IMfaStore mfa,
    ITotpProvider totp,
    IMfaSecretProtector protector,
    IIdentityTransaction transactions,
    TimeProvider timeProvider) : IBeginMfaEnrollment
{
    public Task<IdentityResult<BeginMfaEnrollmentResult>> ExecuteAsync(
        BeginMfaEnrollmentCommand command,
        CancellationToken cancellationToken) =>
        transactions.ExecuteAsync(async ct =>
        {
            // Serialize concurrent enrollments for one employee on the credential row.
            var credential = await credentials.GetActiveByEmployeeIdForUpdateAsync(command.EmployeeId, ct);
            var employee = await employees.GetByIdAsync(command.EmployeeId, ct);
            if (employee is null || credential is null)
            {
                return (false, IdentityResult<BeginMfaEnrollmentResult>.Failure(
                    IdentityErrorCodes.NotFound,
                    "Employee was not found."));
            }

            if (employee.Status == EmploymentStatus.Deactivated)
            {
                return (false, IdentityResult<BeginMfaEnrollmentResult>.Failure(
                    IdentityErrorCodes.Disabled,
                    "MFA cannot be enrolled for this account."));
            }

            var now = timeProvider.GetUtcNow();
            var reused = await TryReuseOutstandingAsync(employee.EmployeeId, now, ct);
            if (reused is not null)
            {
                await mfa.CompleteOtherOutstandingEnrollmentChallengesAsync(
                    employee.EmployeeId,
                    reused.ChallengeId,
                    now,
                    ct);
                return (true, IdentityResult<BeginMfaEnrollmentResult>.Success(reused));
            }

            var secret = totp.CreateSecret();
            var enrollment = new MfaEnrollment
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.EmployeeId,
                MethodType = MfaMethodType.Totp,
                ProtectedSecret = protector.Protect(secret),
                CreatedAt = now,
                ExpiresAt = now.Add(IdentityDurations.MfaEnrollment),
            };
            var challenge = new MfaChallenge
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.EmployeeId,
                EnrollmentId = enrollment.Id,
                Purpose = MfaChallengePurpose.Enrollment,
                CreatedAt = now,
                ExpiresAt = enrollment.ExpiresAt,
            };

            await mfa.AddEnrollmentAsync(enrollment, ct);
            await mfa.AddChallengeAsync(challenge, ct);
            await unitOfWork.SaveChangesAsync(ct);
            await mfa.CompleteOtherOutstandingEnrollmentChallengesAsync(employee.EmployeeId, challenge.Id, now, ct);
            return (true, IdentityResult<BeginMfaEnrollmentResult>.Success(
                new BeginMfaEnrollmentResult(enrollment.Id, totp.FormatSecret(secret), challenge.Id)));
        }, cancellationToken);

    private async Task<BeginMfaEnrollmentResult?> TryReuseOutstandingAsync(
        Guid employeeId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var challenge = await mfa.GetActiveEnrollmentChallengeByEmployeeIdAsync(
            employeeId,
            now,
            cancellationToken);
        if (challenge is null || challenge.EnrollmentId is null)
        {
            return null;
        }

        var enrollment = await mfa.GetEnrollmentByIdAsync(challenge.EnrollmentId.Value, cancellationToken);
        if (enrollment is null || enrollment.ConfirmedAt is not null || enrollment.ExpiresAt <= now)
        {
            await mfa.CompleteOtherOutstandingEnrollmentChallengesAsync(
                employeeId,
                Guid.Empty,
                now,
                cancellationToken);
            return null;
        }

        try
        {
            var secret = protector.Unprotect(enrollment.ProtectedSecret);
            return new BeginMfaEnrollmentResult(enrollment.Id, totp.FormatSecret(secret), challenge.Id);
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException or ArgumentException)
        {
            await mfa.CompleteOtherOutstandingEnrollmentChallengesAsync(
                employeeId,
                Guid.Empty,
                now,
                cancellationToken);
            return null;
        }
    }
}
