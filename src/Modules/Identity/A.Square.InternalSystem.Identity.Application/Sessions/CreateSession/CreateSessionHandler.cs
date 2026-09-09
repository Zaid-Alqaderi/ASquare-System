using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Sessions.CreateSession;

public sealed record CreateSessionCommand(Guid EmployeeId);

public sealed record CreateSessionResult(Guid SessionId, string RefreshToken);

public interface ICreateSession
{
    Task<IdentityResult<CreateSessionResult>> ExecuteAsync(
        CreateSessionCommand command,
        CancellationToken cancellationToken);
}

public sealed class CreateSessionHandler(
    IEmployeeStore employees,
    IEmployeeSessionStore sessions,
    ISessionTokenProvider sessionTokens,
    TimeProvider timeProvider) : ICreateSession
{
    public async Task<IdentityResult<CreateSessionResult>> ExecuteAsync(
        CreateSessionCommand command,
        CancellationToken cancellationToken)
    {
        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult<CreateSessionResult>.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (employee.Status != EmployeeStatus.Active)
        {
            return IdentityResult<CreateSessionResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "A session can only be created for an active employee.");
        }

        var now = timeProvider.GetUtcNow();
        var issued = sessionTokens.Create();
        var session = SessionFactory.Create(employee.Id, employee.AuthenticationVersion, issued.TokenHash, now);
        await sessions.AddAsync(session, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult<CreateSessionResult>.Success(new CreateSessionResult(session.Id, issued.Token));
    }
}
