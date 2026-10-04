using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Mfa;

namespace A.Square.InternalSystem.Identity.Application.Mfa.ConfirmEnrollment;

public sealed record ConfirmMfaEnrollmentCommand(Guid ChallengeId, string Code);

public sealed record ConfirmMfaEnrollmentResult(IReadOnlyList<string> RecoveryCodes);

public interface IConfirmMfaEnrollment
{
    Task<IdentityResult<ConfirmMfaEnrollmentResult>> ExecuteAsync(
        ConfirmMfaEnrollmentCommand command,
        CancellationToken cancellationToken);
}

public sealed class ConfirmMfaEnrollmentHandler(
    IEmployeeCredentialStore credentials,
    IIdentityUnitOfWork unitOfWork,
    IIdentityAuditWriter audit,
    IMfaStore mfa,
    ITotpProvider totp,
    IMfaSecretProtector protector,
    ISecureTokenGenerator tokens,
    TimeProvider timeProvider) : IConfirmMfaEnrollment
{
    public async Task<IdentityResult<ConfirmMfaEnrollmentResult>> ExecuteAsync(
        ConfirmMfaEnrollmentCommand command,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var challenge = await mfa.GetChallengeByIdAsync(command.ChallengeId, cancellationToken);
        if (challenge is null ||
            challenge.Purpose != MfaChallengePurpose.Enrollment ||
            challenge.CompletedAt is not null ||
            challenge.ExpiresAt <= now ||
            challenge.EnrollmentId is null)
        {
            return IdentityResult<ConfirmMfaEnrollmentResult>.Failure(
                IdentityErrorCodes.Expired,
                "The MFA enrollment challenge is invalid or expired.");
        }

        var enrollment = await mfa.GetEnrollmentByIdAsync(challenge.EnrollmentId.Value, cancellationToken);
        if (enrollment is null || enrollment.ConfirmedAt is not null || enrollment.ExpiresAt <= now)
        {
            return IdentityResult<ConfirmMfaEnrollmentResult>.Failure(
                IdentityErrorCodes.Expired,
                "The MFA enrollment is invalid or expired.");
        }

        var secret = protector.Unprotect(enrollment.ProtectedSecret);
        if (!totp.Verify(secret, command.Code, now))
        {
            challenge.FailedAttemptCount++;
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return IdentityResult<ConfirmMfaEnrollmentResult>.Failure(
                IdentityErrorCodes.MfaFailed,
                "The MFA code is incorrect.");
        }

        var credential = await credentials.GetActiveByEmployeeIdAsync(enrollment.EmployeeId, cancellationToken);
        if (credential is null)
        {
            return IdentityResult<ConfirmMfaEnrollmentResult>.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        var existing = await mfa.GetVerifiedMethodAsync(credential.EmployeeId, cancellationToken);
        if (existing is not null)
        {
            existing.DisabledAt = now;
            existing.IsVerified = false;
        }

        await mfa.InvalidateUnusedRecoveryCodesAsync(credential.EmployeeId, now, cancellationToken);
        var recoveryCodes = Enumerable.Range(0, 8).Select(_ => tokens.Generate()[..10].ToUpperInvariant()).ToArray();
        await mfa.AddRecoveryCodesAsync(
            recoveryCodes.Select(code => new RecoveryCode
            {
                Id = Guid.NewGuid(),
                EmployeeId = credential.EmployeeId,
                CodeHash = tokens.Hash(code),
                CreatedAt = now,
            }).ToArray(),
            cancellationToken);

        await mfa.AddMethodAsync(new MfaMethod
        {
            Id = Guid.NewGuid(),
            EmployeeId = credential.EmployeeId,
            MethodType = enrollment.MethodType,
            ProtectedSecret = enrollment.ProtectedSecret,
            IsVerified = true,
            CreatedAt = now,
            VerifiedAt = now,
        }, cancellationToken);

        enrollment.ConfirmedAt = now;
        challenge.CompletedAt = now;
        credential.MfaEnabled = true;
        credential.AuthenticationVersion++;
        credential.UpdatedAt = now;
        await audit.RecordAsync(
            new IdentityAuditEvent(
                credential.EmployeeId,
                IdentityAuditCodes.MfaEnrolled,
                Denied: false,
                AuthenticationVersion: credential.AuthenticationVersion),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult<ConfirmMfaEnrollmentResult>.Success(new ConfirmMfaEnrollmentResult(recoveryCodes));
    }
}
