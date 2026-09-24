using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Sessions.RevokeAllSessions;

public sealed record RevokeAllSessionsCommand(Guid EmployeeId, bool IncrementAuthenticationVersion = true);

public interface IRevokeAllSessions
{
    Task<IdentityResult> ExecuteAsync(RevokeAllSessionsCommand command, CancellationToken cancellationToken);
}

public sealed class RevokeAllSessionsHandler(
    IEmployeeStore employees,
    IEmployeeSessionStore sessions,
    TimeProvider timeProvider) : IRevokeAllSessions
{
    public async Task<IdentityResult> ExecuteAsync(
        RevokeAllSessionsCommand command,
        CancellationToken cancellationToken)
    {
        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        var now = timeProvider.GetUtcNow();
        await RevokeActiveSessions.ExecuteAsync(sessions, employee.Id, now, cancellationToken);
        if (command.IncrementAuthenticationVersion)
        {
            employee.AuthenticationVersion++;
        }

        employee.UpdatedAt = now;
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
