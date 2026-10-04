using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.Identity.Application.Mfa.Enrollment;

public sealed record ValidateMfaEnrollmentTokenCommand(string Token);

public sealed record ValidateMfaEnrollmentTokenResult(string EnrollmentProof);

public interface IValidateMfaEnrollmentToken
{
    Task<IdentityResult<ValidateMfaEnrollmentTokenResult>> ExecuteAsync(
        ValidateMfaEnrollmentTokenCommand command,
        CancellationToken cancellationToken);
}

public sealed class ValidateMfaEnrollmentTokenHandler(
    IEmployeeDirectory employees,
    IEmployeeCredentialStore credentials,
    IMfaEnrollmentTokenStore enrollmentTokens,
    IMfaStore mfa,
    ISecureTokenGenerator tokens,
    ISignedProofIssuer proofs,
    TimeProvider timeProvider) : IValidateMfaEnrollmentToken
{
    public async Task<IdentityResult<ValidateMfaEnrollmentTokenResult>> ExecuteAsync(
        ValidateMfaEnrollmentTokenCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Token))
        {
            return EnrollmentErrors.Invalid<ValidateMfaEnrollmentTokenResult>();
        }

        var now = timeProvider.GetUtcNow();
        Domain.Mfa.MfaEnrollmentToken? enrollmentToken;
        try
        {
            enrollmentToken = await enrollmentTokens.GetActiveByTokenHashAsync(
                tokens.Hash(command.Token),
                now,
                cancellationToken);
        }
        catch (ArgumentException)
        {
            return EnrollmentErrors.Invalid<ValidateMfaEnrollmentTokenResult>();
        }

        if (enrollmentToken is null)
        {
            return EnrollmentErrors.Invalid<ValidateMfaEnrollmentTokenResult>();
        }

        var employee = await employees.GetByIdAsync(enrollmentToken.EmployeeId, cancellationToken);
        if (employee is null || employee.Status == EmploymentStatus.Deactivated)
        {
            return EnrollmentErrors.Invalid<ValidateMfaEnrollmentTokenResult>();
        }

        var credential = await credentials.GetActiveByEmployeeIdAsync(employee.EmployeeId, cancellationToken);
        if (credential is null)
        {
            return EnrollmentErrors.Invalid<ValidateMfaEnrollmentTokenResult>();
        }

        var enrolled = await mfa.GetVerifiedMethodAsync(employee.EmployeeId, cancellationToken);
        if (enrolled is not null)
        {
            return EnrollmentErrors.Invalid<ValidateMfaEnrollmentTokenResult>();
        }

        var proof = proofs.IssueMfaEnrollment(employee.EmployeeId, now);
        return IdentityResult<ValidateMfaEnrollmentTokenResult>.Success(
            new ValidateMfaEnrollmentTokenResult(proof));
    }
}
