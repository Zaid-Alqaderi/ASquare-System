using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Mfa;
using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.Identity.Application.Activation.CompleteActivation;

public sealed record CompleteActivationCommand(string ActivationProof, string Password);

public sealed record CompleteActivationResult(string MfaEnrollmentToken);

public interface ICompleteActivation
{
    Task<IdentityResult<CompleteActivationResult>> ExecuteAsync(
        CompleteActivationCommand command,
        CancellationToken cancellationToken);
}

public sealed class CompleteActivationHandler(
    IEmployeeDirectory employees,
    IEmployeeActivationStore activations,
    IEmployeeCredentialStore credentials,
    IMfaEnrollmentTokenStore enrollmentTokens,
    IIdentityUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ISecureTokenGenerator tokens,
    ISignedProofValidator proofValidator,
    IIdentityTransaction transactions,
    TimeProvider timeProvider) : ICompleteActivation
{
    public async Task<IdentityResult<CompleteActivationResult>> ExecuteAsync(
        CompleteActivationCommand command,
        CancellationToken cancellationToken)
    {
        if (!IdentityPasswordRules.IsValid(command.Password))
        {
            return IdentityResult<CompleteActivationResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                IdentityPasswordRules.FailureMessage);
        }

        var now = timeProvider.GetUtcNow();
        var proof = proofValidator.ValidateEmployeeActivation(command.ActivationProof, now);
        if (!proof.Succeeded || proof.Value is null || proof.Value.ActivationId is null)
        {
            return ActivationErrors.Invalid<CompleteActivationResult>();
        }

        try
        {
            return await transactions.ExecuteAsync(async ct =>
            {
                var activation = await activations.GetByIdAsync(proof.Value.ActivationId.Value, ct);
                if (activation is null
                    || activation.EmployeeId != proof.Value.EmployeeId
                    || activation.ConsumedAt is not null
                    || activation.ExpiresAt <= now)
                {
                    return (false, ActivationErrors.Invalid<CompleteActivationResult>());
                }

                var employee = await employees.GetByIdAsync(activation.EmployeeId, ct);
                if (employee is null || employee.Status != EmploymentStatus.PendingOnboarding)
                {
                    return (false, ActivationErrors.Invalid<CompleteActivationResult>());
                }

                var consumed = await activations.ConsumeIfActiveAsync(activation.Id, now, ct);
                if (consumed != 1)
                {
                    return (false, ActivationErrors.Invalid<CompleteActivationResult>());
                }

                var existing = await credentials.GetActiveByEmployeeIdAsync(employee.EmployeeId, ct);
                var passwordHash = passwordHasher.Hash(command.Password);
                if (existing is null)
                {
                    await credentials.AddAsync(new EmployeeCredential
                    {
                        Id = Guid.NewGuid(),
                        EmployeeId = employee.EmployeeId,
                        PasswordHash = passwordHash,
                        AuthenticationVersion = 1,
                        CreatedAt = now,
                        UpdatedAt = now,
                    }, ct);
                }
                else
                {
                    existing.PasswordHash = passwordHash;
                    existing.UpdatedAt = now;
                }

                await enrollmentTokens.InvalidateOutstandingAsync(employee.EmployeeId, now, ct);
                var rawEnrollmentToken = tokens.Generate();
                await enrollmentTokens.AddAsync(new MfaEnrollmentToken
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = employee.EmployeeId,
                    TokenHash = tokens.Hash(rawEnrollmentToken),
                    CreatedAt = now,
                    ExpiresAt = now.Add(IdentityDurations.MfaEnrollment),
                }, ct);
                await unitOfWork.SaveChangesAsync(ct);
                return (true, IdentityResult<CompleteActivationResult>.Success(
                    new CompleteActivationResult(rawEnrollmentToken)));
            }, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return ActivationErrors.Invalid<CompleteActivationResult>();
        }
    }
}
