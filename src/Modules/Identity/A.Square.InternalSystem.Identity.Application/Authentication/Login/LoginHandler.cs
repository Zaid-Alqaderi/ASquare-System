using A.Square.InternalSystem.Identity.Application.Authentication.VerifyCredentials;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Mfa;

namespace A.Square.InternalSystem.Identity.Application.Authentication.Login;

public sealed record LoginCommand(string Email, string Password);

public sealed record LoginResult(
    Guid EmployeeId,
    Guid? SessionId,
    string? RefreshToken,
    Guid? MfaChallengeId,
    bool MfaRequired);

public interface ILogin
{
    Task<IdentityResult<LoginResult>> ExecuteAsync(LoginCommand command, CancellationToken cancellationToken);
}

public sealed class LoginHandler(
    IVerifyCredentials verifyCredentials,
    IEmployeeStore employees,
    IEmployeeSessionStore sessions,
    IMfaStore mfa,
    ISessionTokenProvider sessionTokens,
    TimeProvider timeProvider) : ILogin
{
    public async Task<IdentityResult<LoginResult>> ExecuteAsync(
        LoginCommand command,
        CancellationToken cancellationToken)
    {
        var verification = await verifyCredentials.ExecuteAsync(
            new VerifyCredentialsCommand(command.Email, command.Password),
            cancellationToken);
        if (!verification.Succeeded)
        {
            return IdentityResult<LoginResult>.Failure(verification.Error!.Code, verification.Error.Message);
        }

        var employee = await employees.GetByIdAsync(verification.Value!.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult<LoginResult>.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        var now = timeProvider.GetUtcNow();
        if (verification.Value.MfaRequired)
        {
            var challenge = new MfaChallenge
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                Purpose = MfaChallengePurpose.Authentication,
                CreatedAt = now,
                ExpiresAt = now.Add(IdentityDurations.MfaChallenge),
            };
            await mfa.AddChallengeAsync(challenge, cancellationToken);
            await employees.SaveChangesAsync(cancellationToken);
            return IdentityResult<LoginResult>.Success(new LoginResult(
                employee.Id,
                null,
                null,
                challenge.Id,
                true));
        }

        var issued = sessionTokens.Create();
        var session = SessionFactory.Create(employee.Id, employee.AuthenticationVersion, issued.TokenHash, now);
        employee.LastLoginAt = now;
        employee.UpdatedAt = now;
        await sessions.AddAsync(session, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult<LoginResult>.Success(new LoginResult(
            employee.Id,
            session.Id,
            issued.Token,
            null,
            false));
    }
}
