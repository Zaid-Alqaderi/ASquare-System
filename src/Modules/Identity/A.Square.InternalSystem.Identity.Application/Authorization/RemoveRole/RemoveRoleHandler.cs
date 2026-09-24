using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Authorization.RemoveRole;

public sealed record RemoveRoleCommand(Guid EmployeeId, Guid RoleId);

public interface IRemoveRole
{
    Task<IdentityResult> ExecuteAsync(RemoveRoleCommand command, CancellationToken cancellationToken);
}

public sealed class RemoveRoleHandler(
    IEmployeeStore employees,
    IAuthorizationStore authorization,
    TimeProvider timeProvider) : IRemoveRole
{
    public async Task<IdentityResult> ExecuteAsync(RemoveRoleCommand command, CancellationToken cancellationToken)
    {
        var assignment = await authorization.GetActiveAssignmentAsync(
            command.EmployeeId,
            command.RoleId,
            cancellationToken);
        if (assignment is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "The role assignment was not found.");
        }

        assignment.RevokedAt = timeProvider.GetUtcNow();
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
