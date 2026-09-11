using System.Security.Claims;
using System.Security.Cryptography;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Infrastructure.Security;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace A.Square.InternalSystem.FunctionalTests;

public sealed class SignedProofTests
{
    [Fact]
    public void Employee_activation_proof_validates_with_purpose_and_activation_id()
    {
        var pem = MfaPendingProofTests.CreatePrivateKeyPem();
        var service = new RsaMfaPendingProofService(pem);
        var employeeId = Guid.Parse("40000000-0000-0000-0000-000000000002");
        var activationId = Guid.Parse("40000000-0000-0000-0000-000000000003");
        var now = DateTimeOffset.Parse("2026-09-10T08:00:00Z");

        var token = service.IssueEmployeeActivation(employeeId, activationId, now);
        var result = service.ValidateEmployeeActivation(token, now);

        Assert.True(result.Succeeded);
        Assert.Equal(employeeId, result.Value!.EmployeeId);
        Assert.Equal(activationId, result.Value.ActivationId);
        Assert.Equal(IdentityProofs.EmployeeActivationPurpose, result.Value.Purpose);
        Assert.False(service.Validate(token, now).Succeeded);
        Assert.False(service.ValidateMfaEnrollment(token, now).Succeeded);
    }

    [Fact]
    public void Mfa_enrollment_proof_validates_with_purpose_and_is_not_a_login_proof()
    {
        var pem = MfaPendingProofTests.CreatePrivateKeyPem();
        var service = new RsaMfaPendingProofService(pem);
        var employeeId = Guid.NewGuid();
        var now = DateTimeOffset.Parse("2026-09-10T08:00:00Z");

        var token = service.IssueMfaEnrollment(employeeId, now);
        var result = service.ValidateMfaEnrollment(token, now);

        Assert.True(result.Succeeded);
        Assert.Equal(employeeId, result.Value!.EmployeeId);
        Assert.Equal(IdentityProofs.MfaEnrollmentPurpose, result.Value.Purpose);
        Assert.Null(result.Value.ActivationId);
        Assert.False(service.Validate(token, now).Succeeded);
        Assert.False(service.ValidateEmployeeActivation(token, now).Succeeded);
    }

    [Fact]
    public void Employee_activation_proof_rejects_wrong_purpose_audience_and_expiry()
    {
        var pem = MfaPendingProofTests.CreatePrivateKeyPem();
        var service = new RsaMfaPendingProofService(pem);
        var employeeId = Guid.NewGuid();
        var activationId = Guid.NewGuid();
        var now = DateTimeOffset.Parse("2026-09-10T08:00:00Z");
        using var rsa = RSA.Create();
        rsa.ImportFromPem(pem);

        var loginProof = service.Issue(employeeId, now);
        Assert.False(service.ValidateEmployeeActivation(loginProof, now).Succeeded);

        var wrongAudience = CreateToken(
            rsa,
            employeeId,
            now,
            IdentityProofs.EmployeeActivationPurpose,
            "mfa-worker",
            IdentityDurations.ActivationProof,
            activationId);
        Assert.False(service.ValidateEmployeeActivation(wrongAudience, now).Succeeded);

        var valid = service.IssueEmployeeActivation(employeeId, activationId, now);
        var expired = service.ValidateEmployeeActivation(
            valid,
            now.Add(IdentityDurations.ActivationProof).Add(MfaPendingProof.ClockSkew));
        Assert.False(expired.Succeeded);
        Assert.Equal(IdentityErrorCodes.Expired, expired.Error!.Code);
    }

    private static string CreateToken(
        RSA rsa,
        Guid employeeId,
        DateTimeOffset now,
        string purpose,
        string audience,
        TimeSpan lifetime,
        Guid? activationId)
    {
        var issuedAt = now.UtcDateTime;
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, employeeId.ToString()),
            new(MfaPendingProof.PurposeClaim, purpose),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };
        if (activationId is not null)
        {
            claims.Add(new Claim(IdentityProofs.ActivationIdClaim, activationId.Value.ToString()));
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = MfaPendingProof.Issuer,
            Audience = audience,
            Subject = new ClaimsIdentity(claims),
            NotBefore = issuedAt,
            IssuedAt = issuedAt,
            Expires = issuedAt.Add(lifetime),
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256),
        });
    }
}
