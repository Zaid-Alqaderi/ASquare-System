using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Passwords.ValidatePasswordReset;

public sealed record ValidatePasswordResetCommand(string Token);

public sealed record ValidatePasswordResetResult(string PasswordResetProof);

public interface IValidatePasswordReset
{
    Task<IdentityResult<ValidatePasswordResetResult>> ExecuteAsync(
        ValidatePasswordResetCommand command,
        CancellationToken cancellationToken);
}

public sealed class ValidatePasswordResetHandler(
    IEmployeeStore employees,
    IPasswordResetTokenStore resets,
    ISecureTokenGenerator tokens,
    ISignedProofIssuer proofs,
    TimeProvider timeProvider) : IValidatePasswordReset
{
    public async Task<IdentityResult<ValidatePasswordResetResult>> ExecuteAsync(
        ValidatePasswordResetCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Token))
        {
            return PasswordResetErrors.Invalid<ValidatePasswordResetResult>();
        }

        var now = timeProvider.GetUtcNow();
        Domain.PasswordReset.PasswordResetToken? reset;
        try
        {
            reset = await resets.GetActiveByTokenHashAsync(
                tokens.Hash(command.Token),
                now,
                cancellationToken);
        }
        catch (ArgumentException)
        {
            return PasswordResetErrors.Invalid<ValidatePasswordResetResult>();
        }

        if (reset is null)
        {
            return PasswordResetErrors.Invalid<ValidatePasswordResetResult>();
        }

        var employee = await employees.GetByIdAsync(reset.EmployeeId, cancellationToken);
        if (employee is null
            || employee.Status is EmployeeStatus.Pending
                or EmployeeStatus.Disabled
                or EmployeeStatus.Offboarded)
        {
            return PasswordResetErrors.Invalid<ValidatePasswordResetResult>();
        }

        var proof = proofs.IssuePasswordReset(employee.Id, reset.Id, now);
        return IdentityResult<ValidatePasswordResetResult>.Success(
            new ValidatePasswordResetResult(proof));
    }
}
