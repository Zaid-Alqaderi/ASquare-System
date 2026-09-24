using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.Identity.Application.Passwords.SetInitialPassword;

public sealed record SetInitialPasswordCommand(Guid EmployeeId, string Password);

public interface ISetInitialPassword
{
    Task<IdentityResult> ExecuteAsync(SetInitialPasswordCommand command, CancellationToken cancellationToken);
}

public sealed class SetInitialPasswordHandler(
    IEmployeeDirectory employees,
    IEmployeeCredentialStore credentials,
    IIdentityUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider) : ISetInitialPassword
{
    public async Task<IdentityResult> ExecuteAsync(
        SetInitialPasswordCommand command,
        CancellationToken cancellationToken)
    {
        if (!IdentityPasswordRules.IsValid(command.Password))
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, IdentityPasswordRules.FailureMessage);
        }

        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (employee.Status != EmploymentStatus.PendingOnboarding)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "Initial password can only be set while pending.");
        }

        if (await credentials.GetActiveByEmployeeIdAsync(employee.EmployeeId, cancellationToken) is not null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.Conflict, "An initial password has already been set.");
        }

        var now = timeProvider.GetUtcNow();
        await credentials.AddAsync(new EmployeeCredential
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.EmployeeId,
            PasswordHash = passwordHasher.Hash(command.Password),
            AuthenticationVersion = 1,
            CreatedAt = now,
            UpdatedAt = now,
        }, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
