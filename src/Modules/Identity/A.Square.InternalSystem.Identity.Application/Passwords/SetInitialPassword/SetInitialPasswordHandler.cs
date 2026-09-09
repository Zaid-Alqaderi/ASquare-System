using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Passwords.SetInitialPassword;

public sealed record SetInitialPasswordCommand(Guid EmployeeId, string Password);

public interface ISetInitialPassword
{
    Task<IdentityResult> ExecuteAsync(SetInitialPasswordCommand command, CancellationToken cancellationToken);
}

public sealed class SetInitialPasswordHandler(
    IEmployeeStore employees,
    IEmployeeCredentialStore credentials,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider) : ISetInitialPassword
{
    public async Task<IdentityResult> ExecuteAsync(
        SetInitialPasswordCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Password) || command.Password.Length < 12)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "Password must be at least 12 characters.");
        }

        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (employee.Status != EmployeeStatus.Pending)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "Initial password can only be set while pending.");
        }

        if (await credentials.GetActiveByEmployeeIdAsync(employee.Id, cancellationToken) is not null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.Conflict, "An initial password has already been set.");
        }

        var now = timeProvider.GetUtcNow();
        await credentials.AddAsync(new EmployeeCredential
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            PasswordHash = passwordHasher.Hash(command.Password),
            CreatedAt = now,
            UpdatedAt = now,
        }, cancellationToken);
        employee.UpdatedAt = now;
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
