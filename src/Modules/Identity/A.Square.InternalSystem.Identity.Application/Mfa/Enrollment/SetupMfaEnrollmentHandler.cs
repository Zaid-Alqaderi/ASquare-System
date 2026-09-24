using A.Square.InternalSystem.Identity.Application.Mfa.BeginEnrollment;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Mfa.Enrollment;

public sealed record SetupMfaEnrollmentCommand(string EnrollmentProof);

public sealed record SetupMfaEnrollmentResult(
    Guid EnrollmentId,
    string SharedSecret,
    Guid ChallengeId,
    string OtpauthUrl);

public interface ISetupMfaEnrollment
{
    Task<IdentityResult<SetupMfaEnrollmentResult>> ExecuteAsync(
        SetupMfaEnrollmentCommand command,
        CancellationToken cancellationToken);
}

public sealed class SetupMfaEnrollmentHandler(
    IEmployeeStore employees,
    IEmployeeCredentialStore credentials,
    IMfaStore mfa,
    ISignedProofValidator proofs,
    IBeginMfaEnrollment beginEnrollment,
    TimeProvider timeProvider) : ISetupMfaEnrollment
{
    public async Task<IdentityResult<SetupMfaEnrollmentResult>> ExecuteAsync(
        SetupMfaEnrollmentCommand command,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var proof = proofs.ValidateMfaEnrollment(command.EnrollmentProof, now);
        if (!proof.Succeeded || proof.Value is null)
        {
            return EnrollmentErrors.Invalid<SetupMfaEnrollmentResult>();
        }

        var employee = await employees.GetByIdAsync(proof.Value.EmployeeId, cancellationToken);
        if (employee is null || employee.Status != EmployeeStatus.Pending)
        {
            return EnrollmentErrors.Invalid<SetupMfaEnrollmentResult>();
        }

        var credential = await credentials.GetActiveByEmployeeIdAsync(employee.Id, cancellationToken);
        if (credential is null)
        {
            return EnrollmentErrors.Invalid<SetupMfaEnrollmentResult>();
        }

        var enrolled = await mfa.GetVerifiedMethodAsync(employee.Id, cancellationToken);
        if (enrolled is not null)
        {
            return EnrollmentErrors.Invalid<SetupMfaEnrollmentResult>();
        }

        var begun = await beginEnrollment.ExecuteAsync(
            new BeginMfaEnrollmentCommand(employee.Id),
            cancellationToken);
        if (!begun.Succeeded || begun.Value is null)
        {
            return EnrollmentErrors.Invalid<SetupMfaEnrollmentResult>();
        }

        return IdentityResult<SetupMfaEnrollmentResult>.Success(new SetupMfaEnrollmentResult(
            begun.Value.EnrollmentId,
            begun.Value.SharedSecret,
            begun.Value.ChallengeId,
            MfaOtpauth.Build(employee.Email, begun.Value.SharedSecret)));
    }
}
