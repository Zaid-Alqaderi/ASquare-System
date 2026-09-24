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
    IEmployeeStore employees,
    IMfaStore mfa,
    ISecureTokenGenerator tokens,
    TimeProvider timeProvider) : IRegenerateRecoveryCodes
{
    public async Task<IdentityResult<RegenerateRecoveryCodesResult>> ExecuteAsync(
        RegenerateRecoveryCodesCommand command,
        CancellationToken cancellationToken)
    {
        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult<RegenerateRecoveryCodesResult>.Failure(
                IdentityErrorCodes.NotFound,
                "Employee was not found.");
        }

        if (!employee.MfaEnabled)
        {
            return IdentityResult<RegenerateRecoveryCodesResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "MFA is not enabled.");
        }

        var now = timeProvider.GetUtcNow();
        await mfa.InvalidateUnusedRecoveryCodesAsync(employee.Id, now, cancellationToken);
        var recoveryCodes = Enumerable.Range(0, 8).Select(_ => tokens.Generate()[..10].ToUpperInvariant()).ToArray();
        await mfa.AddRecoveryCodesAsync(
            recoveryCodes.Select(code => new RecoveryCode
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                CodeHash = tokens.Hash(code),
                CreatedAt = now,
            }).ToArray(),
            cancellationToken);
        employee.AuthenticationVersion++;
        employee.UpdatedAt = now;
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult<RegenerateRecoveryCodesResult>.Success(new RegenerateRecoveryCodesResult(recoveryCodes));
    }
}
