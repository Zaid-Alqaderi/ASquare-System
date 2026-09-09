using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Activation.ActivateEmployee;

public sealed record ActivateEmployeeCommand(string Token);

public interface IActivateEmployee
{
    Task<IdentityResult> ExecuteAsync(ActivateEmployeeCommand command, CancellationToken cancellationToken);
}

public sealed class ActivateEmployeeHandler(
    IEmployeeStore employees,
    IEmployeeActivationStore activations,
    IEmployeeCredentialStore credentials,
    IMfaStore mfa,
    ISecureTokenGenerator tokens,
    TimeProvider timeProvider) : IActivateEmployee
{
    public async Task<IdentityResult> ExecuteAsync(
        ActivateEmployeeCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Token))
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "Activation token is required.");
        }

        var now = timeProvider.GetUtcNow();
        var activation = await activations.GetActiveByTokenHashAsync(tokens.Hash(command.Token), now, cancellationToken);
        if (activation is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.Expired, "The activation token is invalid or expired.");
        }

        var employee = await employees.GetByIdAsync(activation.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (employee.Status != EmployeeStatus.Pending)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "The employee is not pending activation.");
        }

        var credential = await credentials.GetActiveByEmployeeIdAsync(employee.Id, cancellationToken);
        if (credential is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "An initial password must be set before activation.");
        }

        var method = await mfa.GetVerifiedMethodAsync(employee.Id, cancellationToken);
        if (method is null || !employee.MfaEnabled)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "MFA enrollment must be completed before activation.");
        }

        activation.ConsumedAt = now;
        employee.Status = EmployeeStatus.Active;
        IdentityLockoutPolicy.ClearFailures(employee, now);
        employee.UpdatedAt = now;
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
