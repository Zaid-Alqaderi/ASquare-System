using A.Square.InternalSystem.Identity.Application.Authentication.VerifyCredentials;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Organization.Domain;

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
    IEmployeeDirectory employees,
    IEmployeeCredentialStore credentials,
    IEmployeeSessionStore sessions,
    IIdentityUnitOfWork unitOfWork,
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

        var credential = await credentials.GetActiveByEmployeeIdAsync(employee.EmployeeId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        if (employee.Status != EmploymentStatus.Active
            || credential is null
            || AccountGate.Evaluate(employee, credential, now) is not null)
        {
            return IdentityResult<CreateSessionResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "A session can only be created for an active employee.");
        }

        var issued = sessionTokens.Create();
        var session = SessionFactory.Create(employee.EmployeeId, credential.AuthenticationVersion, issued.TokenHash, now);
        await sessions.AddAsync(session, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult<CreateSessionResult>.Success(new CreateSessionResult(session.Id, issued.Token));
    }
}
