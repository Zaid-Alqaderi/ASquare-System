using A.Square.InternalSystem.Identity.Application.Authentication.VerifyCredentials;

namespace A.Square.InternalSystem.Identity.Application.Authentication.Login;

public sealed record LoginCommand(string Email, string Password);

public sealed record LoginResult(Guid EmployeeId, string MfaPendingProof);

public interface ILogin
{
    Task<IdentityResult<LoginResult>> ExecuteAsync(LoginCommand command, CancellationToken cancellationToken);
}

public sealed class LoginHandler(IVerifyCredentials verifyCredentials) : ILogin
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

        return IdentityResult<LoginResult>.Success(new LoginResult(
            verification.Value!.EmployeeId,
            verification.Value.MfaPendingProof));
    }
}
