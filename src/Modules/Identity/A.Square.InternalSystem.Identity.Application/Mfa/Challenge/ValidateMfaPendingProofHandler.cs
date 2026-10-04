using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Mfa.Challenge;

public sealed record ValidateMfaPendingProofCommand(string MfaPendingProof);

public sealed record ValidateMfaPendingProofResult(DateTimeOffset ExpiresAt);

public interface IValidateMfaPendingProof
{
    Task<IdentityResult<ValidateMfaPendingProofResult>> ExecuteAsync(
        ValidateMfaPendingProofCommand command,
        CancellationToken cancellationToken);
}

/// <summary>
/// Lets the MFA worker ask whether a pending proof is real without verifying anything itself. Read-only: the proof is
/// consumed only when the challenge completes.
/// </summary>
public sealed class ValidateMfaPendingProofHandler(
    IMfaPendingProofValidator proofs,
    TimeProvider timeProvider) : IValidateMfaPendingProof
{
    public async Task<IdentityResult<ValidateMfaPendingProofResult>> ExecuteAsync(
        ValidateMfaPendingProofCommand command,
        CancellationToken cancellationToken)
    {
        var proof = await proofs.ValidateAsync(command.MfaPendingProof, timeProvider.GetUtcNow(), cancellationToken);
        if (!proof.Succeeded || proof.Value is null)
        {
            return IdentityResult<ValidateMfaPendingProofResult>.Failure(proof.Error!.Code, proof.Error.Message);
        }

        return IdentityResult<ValidateMfaPendingProofResult>.Success(
            new ValidateMfaPendingProofResult(proof.Value.ExpiresAt));
    }
}
