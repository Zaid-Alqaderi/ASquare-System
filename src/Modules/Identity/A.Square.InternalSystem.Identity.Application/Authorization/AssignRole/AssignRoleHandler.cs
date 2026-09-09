using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Authorization;

namespace A.Square.InternalSystem.Identity.Application.Authorization.AssignRole;

public sealed record AssignRoleCommand(Guid EmployeeId, Guid RoleId, Guid? AssignedByEmployeeId);

public interface IAssignRole
{
    Task<IdentityResult> ExecuteAsync(AssignRoleCommand command, CancellationToken cancellationToken);
}

public sealed class AssignRoleHandler(
    IEmployeeStore employees,
    IAuthorizationStore authorization,
    TimeProvider timeProvider) : IAssignRole
{
    public async Task<IdentityResult> ExecuteAsync(AssignRoleCommand command, CancellationToken cancellationToken)
    {
        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        var role = await authorization.GetRoleByIdAsync(command.RoleId, cancellationToken);
        if (role is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Role was not found.");
        }

        if (await authorization.GetActiveAssignmentAsync(employee.Id, role.Id, cancellationToken) is not null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.Conflict, "The employee already has that role.");
        }

        var now = timeProvider.GetUtcNow();
        await authorization.AddAssignmentAsync(new EmployeeRole
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            RoleId = role.Id,
            AssignedByEmployeeId = command.AssignedByEmployeeId,
            AssignedAt = now,
        }, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
