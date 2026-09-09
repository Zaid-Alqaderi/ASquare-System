using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;
using A.Square.InternalSystem.Identity.Domain.Mfa;

namespace A.Square.InternalSystem.Identity.Application.Mfa.BeginEnrollment;

public sealed record BeginMfaEnrollmentCommand(Guid EmployeeId);

public sealed record BeginMfaEnrollmentResult(Guid EnrollmentId, string SharedSecret, Guid ChallengeId);

public interface IBeginMfaEnrollment
{
    Task<IdentityResult<BeginMfaEnrollmentResult>> ExecuteAsync(
        BeginMfaEnrollmentCommand command,
        CancellationToken cancellationToken);
}

public sealed class BeginMfaEnrollmentHandler(
    IEmployeeStore employees,
    IMfaStore mfa,
    ITotpProvider totp,
    IMfaSecretProtector protector,
    TimeProvider timeProvider) : IBeginMfaEnrollment
{
    public async Task<IdentityResult<BeginMfaEnrollmentResult>> ExecuteAsync(
        BeginMfaEnrollmentCommand command,
        CancellationToken cancellationToken)
    {
        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult<BeginMfaEnrollmentResult>.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (employee.Status is EmployeeStatus.Disabled or EmployeeStatus.Offboarded)
        {
            return IdentityResult<BeginMfaEnrollmentResult>.Failure(
                IdentityErrorCodes.Disabled,
                "MFA cannot be enrolled for this account.");
        }

        var now = timeProvider.GetUtcNow();
        var secret = totp.CreateSecret();
        var enrollment = new MfaEnrollment
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            MethodType = MfaMethodType.Totp,
            ProtectedSecret = protector.Protect(secret),
            CreatedAt = now,
            ExpiresAt = now.Add(IdentityDurations.MfaEnrollment),
        };
        var challenge = new MfaChallenge
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            EnrollmentId = enrollment.Id,
            Purpose = MfaChallengePurpose.Enrollment,
            CreatedAt = now,
            ExpiresAt = enrollment.ExpiresAt,
        };

        await mfa.AddEnrollmentAsync(enrollment, cancellationToken);
        await mfa.AddChallengeAsync(challenge, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult<BeginMfaEnrollmentResult>.Success(
            new BeginMfaEnrollmentResult(enrollment.Id, totp.FormatSecret(secret), challenge.Id));
    }
}
