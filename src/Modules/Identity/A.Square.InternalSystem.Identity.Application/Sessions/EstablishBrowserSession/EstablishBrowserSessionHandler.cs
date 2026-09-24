using A.Square.InternalSystem.Identity.Application.Authentication.VerifyCredentials;
using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Sessions.EstablishBrowserSession;

public sealed record EstablishBrowserSessionCommand(string AccessToken, string RefreshToken);

public sealed record EstablishBrowserSessionResult(Guid EmployeeId, Guid SessionId);

public interface IEstablishBrowserSession
{
    Task<IdentityResult<EstablishBrowserSessionResult>> ExecuteAsync(
        EstablishBrowserSessionCommand command,
        CancellationToken cancellationToken);
}

public sealed class EstablishBrowserSessionHandler(
    IEmployeeDirectory employees,
    IEmployeeCredentialStore credentials,
    IEmployeeSessionStore sessions,
    ISessionTokenProvider sessionTokens,
    IHumanAccessTokenValidator accessTokens,
    TimeProvider timeProvider) : IEstablishBrowserSession
{
    public async Task<IdentityResult<EstablishBrowserSessionResult>> ExecuteAsync(
        EstablishBrowserSessionCommand command,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var access = accessTokens.Validate(command.AccessToken, now);
        if (!access.Succeeded || access.Value is null)
        {
            return IdentityResult<EstablishBrowserSessionResult>.Failure(
                IdentityErrorCodes.Unauthorized,
                "The access token is invalid.");
        }

        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return IdentityResult<EstablishBrowserSessionResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "Refresh token is required.");
        }

        var session = await sessions.GetActiveByRefreshHashAsync(
            sessionTokens.Hash(command.RefreshToken),
            cancellationToken);
        if (session is null || session.ExpiresAt <= now)
        {
            return IdentityResult<EstablishBrowserSessionResult>.Failure(
                IdentityErrorCodes.Expired,
                "The session is invalid or expired.");
        }

        if (session.EmployeeId != access.Value.EmployeeId)
        {
            return IdentityResult<EstablishBrowserSessionResult>.Failure(
                IdentityErrorCodes.Unauthorized,
                "The access token is invalid.");
        }

        var employee = await employees.GetByIdAsync(session.EmployeeId, cancellationToken);
        var credential = await credentials.GetActiveByEmployeeIdAsync(session.EmployeeId, cancellationToken);
        if (employee is null || credential is null)
        {
            return IdentityResult<EstablishBrowserSessionResult>.Failure(
                IdentityErrorCodes.Unauthorized,
                "The access token is invalid.");
        }

        var blocked = AccountGate.Evaluate(employee, credential, now);
        if (blocked is not null)
        {
            return IdentityResult<EstablishBrowserSessionResult>.Failure(blocked.Code, blocked.Message);
        }

        if (session.BoundAuthenticationVersion != credential.AuthenticationVersion)
        {
            return IdentityResult<EstablishBrowserSessionResult>.Failure(
                IdentityErrorCodes.Revoked,
                "The session is no longer valid.");
        }

        return IdentityResult<EstablishBrowserSessionResult>.Success(
            new EstablishBrowserSessionResult(employee.EmployeeId, session.Id));
    }
}
