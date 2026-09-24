using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.Identity.Application.Activation.ValidateActivation;

public sealed record ValidateActivationCommand(string Token);

public sealed record ValidateActivationResult(string Email, string ActivationProof);

public interface IValidateActivation
{
    Task<IdentityResult<ValidateActivationResult>> ExecuteAsync(
        ValidateActivationCommand command,
        CancellationToken cancellationToken);
}

public sealed class ValidateActivationHandler(
    IEmployeeDirectory employees,
    IEmployeeActivationStore activations,
    ISecureTokenGenerator tokens,
    ISignedProofIssuer proofs,
    TimeProvider timeProvider) : IValidateActivation
{
    public async Task<IdentityResult<ValidateActivationResult>> ExecuteAsync(
        ValidateActivationCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Token))
        {
            return ActivationErrors.Invalid<ValidateActivationResult>();
        }

        var now = timeProvider.GetUtcNow();
        Domain.Activation.EmployeeActivation? activation;
        try
        {
            activation = await activations.GetActiveByTokenHashAsync(
                tokens.Hash(command.Token),
                now,
                cancellationToken);
        }
        catch (ArgumentException)
        {
            return ActivationErrors.Invalid<ValidateActivationResult>();
        }

        if (activation is null)
        {
            return ActivationErrors.Invalid<ValidateActivationResult>();
        }

        var employee = await employees.GetByIdAsync(activation.EmployeeId, cancellationToken);
        if (employee is null || employee.Status != EmploymentStatus.PendingOnboarding)
        {
            return ActivationErrors.Invalid<ValidateActivationResult>();
        }

        var proof = proofs.IssueEmployeeActivation(employee.EmployeeId, activation.Id, now);
        return IdentityResult<ValidateActivationResult>.Success(
            new ValidateActivationResult(employee.WorkEmail, proof));
    }
}
