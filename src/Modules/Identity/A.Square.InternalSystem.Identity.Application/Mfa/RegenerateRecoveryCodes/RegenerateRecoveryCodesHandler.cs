using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Mfa;

namespace A.Square.InternalSystem.Identity.Application.Mfa.RegenerateRecoveryCodes;

public sealed record RegenerateRecoveryCodesCommand(Guid EmployeeId);

public sealed record RegenerateRecoveryCodesResult(IReadOnlyList<string> RecoveryCodes);

public interface IRegenerateRecoveryCodes
{
    Task<IdentityResult<RegenerateRecoveryCodesResult>> ExecuteAsync(
        RegenerateRecoveryCodesCommand command,
        CancellationToken cancellationToken);
}

public sealed class RegenerateRecoveryCodesHandler(
    IEmployeeCredentialStore credentials,
    IIdentityUnitOfWork unitOfWork,
    IIdentityAuditWriter audit,
    IMfaStore mfa,
    ISecureTokenGenerator tokens,
    TimeProvider timeProvider) : IRegenerateRecoveryCodes
{
    public async Task<IdentityResult<RegenerateRecoveryCodesResult>> ExecuteAsync(
        RegenerateRecoveryCodesCommand command,
        CancellationToken cancellationToken)
    {
        var credential = await credentials.GetActiveByEmployeeIdAsync(command.EmployeeId, cancellationToken);
        if (credential is null)
        {
            return IdentityResult<RegenerateRecoveryCodesResult>.Failure(
                IdentityErrorCodes.NotFound,
                "Employee was not found.");
        }

        if (!credential.MfaEnabled)
        {
            return IdentityResult<RegenerateRecoveryCodesResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "MFA is not enabled.");
        }

        var now = timeProvider.GetUtcNow();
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
        credential.AuthenticationVersion++;
        credential.UpdatedAt = now;
        await audit.RecordAsync(
            new IdentityAuditEvent(
                credential.EmployeeId,
                IdentityAuditCodes.RecoveryCodesRegenerated,
                Denied: false,
                AuthenticationVersion: credential.AuthenticationVersion),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult<RegenerateRecoveryCodesResult>.Success(new RegenerateRecoveryCodesResult(recoveryCodes));
    }
}
