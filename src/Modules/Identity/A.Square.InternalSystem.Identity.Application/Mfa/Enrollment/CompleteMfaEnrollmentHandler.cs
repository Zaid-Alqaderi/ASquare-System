using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Identity.Domain.Mfa;

namespace A.Square.InternalSystem.Identity.Application.Mfa.Enrollment;

public sealed record CompleteMfaEnrollmentCommand(string EnrollmentProof, string Code);

public sealed record CompleteMfaEnrollmentResult(IReadOnlyList<string> RecoveryCodes);

public interface ICompleteMfaEnrollment
{
    Task<IdentityResult<CompleteMfaEnrollmentResult>> ExecuteAsync(
        CompleteMfaEnrollmentCommand command,
        CancellationToken cancellationToken);
}

public sealed class CompleteMfaEnrollmentHandler(
    IEmployeeDirectory employees,
    IEmployeeCredentialStore credentials,
    IIdentityUnitOfWork unitOfWork,
    IIdentityAuditWriter audit,
    IMfaEnrollmentTokenStore enrollmentTokens,
    IMfaStore mfa,
    ITotpProvider totp,
    IMfaSecretProtector protector,
    ISecureTokenGenerator tokens,
    ISignedProofValidator proofs,
    IIdentityTransaction transactions,
    TimeProvider timeProvider) : ICompleteMfaEnrollment
{
    public async Task<IdentityResult<CompleteMfaEnrollmentResult>> ExecuteAsync(
        CompleteMfaEnrollmentCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Code))
        {
            return IdentityResult<CompleteMfaEnrollmentResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "The MFA code is required.");
        }

        var now = timeProvider.GetUtcNow();
        var proof = proofs.ValidateMfaEnrollment(command.EnrollmentProof, now);
        if (!proof.Succeeded || proof.Value is null)
        {
            return EnrollmentErrors.Invalid<CompleteMfaEnrollmentResult>();
        }

        try
        {
            return await transactions.ExecuteAsync(async ct =>
            {
                var employee = await employees.GetByIdAsync(proof.Value.EmployeeId, ct);
                if (employee is null || employee.Status == EmploymentStatus.Deactivated)
                {
                    return (false, EnrollmentErrors.Invalid<CompleteMfaEnrollmentResult>());
                }

                var credential = await credentials.GetActiveByEmployeeIdAsync(employee.EmployeeId, ct);
                if (credential is null)
                {
                    return (false, EnrollmentErrors.Invalid<CompleteMfaEnrollmentResult>());
                }

                var alreadyEnrolled = await mfa.GetVerifiedMethodAsync(employee.EmployeeId, ct);
                if (alreadyEnrolled is not null)
                {
                    return (false, EnrollmentErrors.Invalid<CompleteMfaEnrollmentResult>());
                }

                var challenge = await mfa.GetActiveEnrollmentChallengeByEmployeeIdAsync(employee.EmployeeId, now, ct);
                if (challenge is null || challenge.EnrollmentId is null)
                {
                    return (false, EnrollmentErrors.Invalid<CompleteMfaEnrollmentResult>());
                }

                var enrollment = await mfa.GetEnrollmentByIdAsync(challenge.EnrollmentId.Value, ct);
                if (enrollment is null || enrollment.ConfirmedAt is not null || enrollment.ExpiresAt <= now)
                {
                    return (false, EnrollmentErrors.Invalid<CompleteMfaEnrollmentResult>());
                }

                var secret = protector.Unprotect(enrollment.ProtectedSecret);
                if (!totp.Verify(secret, command.Code, now))
                {
                    challenge.FailedAttemptCount++;
                    await unitOfWork.SaveChangesAsync(ct);
                    return (true, IdentityResult<CompleteMfaEnrollmentResult>.Failure(
                        IdentityErrorCodes.MfaFailed,
                        "The MFA code is incorrect."));
                }

                var consumed = await enrollmentTokens.ConsumeOutstandingIfActiveAsync(employee.EmployeeId, now, ct);
                if (consumed < 1)
                {
                    return (false, EnrollmentErrors.Invalid<CompleteMfaEnrollmentResult>());
                }

                await mfa.InvalidateUnusedRecoveryCodesAsync(employee.EmployeeId, now, ct);
                var recoveryCodes = Enumerable.Range(0, 8)
                    .Select(_ => tokens.Generate()[..10].ToUpperInvariant())
                    .ToArray();
                await mfa.AddRecoveryCodesAsync(
                    recoveryCodes.Select(code => new RecoveryCode
                    {
                        Id = Guid.NewGuid(),
                        EmployeeId = employee.EmployeeId,
                        CodeHash = tokens.Hash(code),
                        CreatedAt = now,
                    }).ToArray(),
                    ct);

                await mfa.AddMethodAsync(new MfaMethod
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = employee.EmployeeId,
                    MethodType = enrollment.MethodType,
                    ProtectedSecret = enrollment.ProtectedSecret,
                    IsVerified = true,
                    CreatedAt = now,
                    VerifiedAt = now,
                }, ct);

                enrollment.ConfirmedAt = now;
                challenge.CompletedAt = now;

                // Enrolling MFA finishes the credential. It does not activate the employee: employment
                // status belongs to Organization and changes through Employment Portal (D-028).
                credential.MfaEnabled = true;
                credential.AuthenticationVersion++;
                IdentityLockoutPolicy.ClearFailures(credential, now);
                await audit.RecordAsync(
                    new IdentityAuditEvent(
                        employee.EmployeeId,
                        IdentityAuditCodes.MfaEnrolled,
                        Denied: false,
                        AuthenticationVersion: credential.AuthenticationVersion),
                    ct);
                await unitOfWork.SaveChangesAsync(ct);
                return (true, IdentityResult<CompleteMfaEnrollmentResult>.Success(
                    new CompleteMfaEnrollmentResult(recoveryCodes)));
            }, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return EnrollmentErrors.Invalid<CompleteMfaEnrollmentResult>();
        }
    }
}
