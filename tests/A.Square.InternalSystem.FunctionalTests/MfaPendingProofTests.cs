using System.Security.Claims;
using System.Security.Cryptography;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Infrastructure.Security;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace A.Square.InternalSystem.FunctionalTests;

public sealed class MfaPendingProofTests
{
    [Fact]
    public void Issued_proof_validates_with_expected_claims()
    {
        var pem = CreatePrivateKeyPem();
        var service = new RsaMfaPendingProofService(pem);
        var employeeId = Guid.Parse("40000000-0000-0000-0000-000000000001");
        var now = DateTimeOffset.Parse("2026-09-10T08:00:00Z");

        var token = service.Issue(employeeId, now);
        var result = service.Validate(token, now);

        Assert.True(result.Succeeded);
        Assert.Equal(employeeId, result.Value!.EmployeeId);
        Assert.False(string.IsNullOrWhiteSpace(result.Value.JwtId));
    }

    [Fact]
    public void Validation_rejects_wrong_audience_purpose_expiry_and_signature()
    {
        var pem = CreatePrivateKeyPem();
        var service = new RsaMfaPendingProofService(pem);
        var employeeId = Guid.NewGuid();
        var now = DateTimeOffset.Parse("2026-09-10T08:00:00Z");
        using var rsa = RSA.Create();
        rsa.ImportFromPem(pem);

        var wrongAudience = CreateToken(rsa, employeeId, now, audience: "human-identity-worker");
        Assert.False(service.Validate(wrongAudience, now).Succeeded);
        Assert.Equal(IdentityErrorCodes.Unauthorized, service.Validate(wrongAudience, now).Error!.Code);

        var wrongPurpose = CreateToken(rsa, employeeId, now, purpose: "session");
        Assert.False(service.Validate(wrongPurpose, now).Succeeded);

        var valid = service.Issue(employeeId, now);
        var expired = service.Validate(valid, now.Add(IdentityDurations.MfaChallenge).Add(MfaPendingProof.ClockSkew));
        Assert.False(expired.Succeeded);
        Assert.Equal(IdentityErrorCodes.Expired, expired.Error!.Code);

        var tampered = valid[..^4] + "AAAA";
        Assert.False(service.Validate(tampered, now).Succeeded);
    }

    [Fact]
    public void Clock_skew_is_thirty_seconds()
    {
        var pem = CreatePrivateKeyPem();
        var service = new RsaMfaPendingProofService(pem);
        var now = DateTimeOffset.Parse("2026-09-10T08:00:00Z");
        var token = service.Issue(Guid.NewGuid(), now);
        var expiresAt = now.Add(IdentityDurations.MfaChallenge);

        Assert.True(service.Validate(token, expiresAt.Add(MfaPendingProof.ClockSkew).AddSeconds(-1)).Succeeded);
        Assert.False(service.Validate(token, expiresAt.Add(MfaPendingProof.ClockSkew)).Succeeded);
    }

    [Fact]
    public void Missing_or_invalid_private_key_fails_closed()
    {
        Assert.Throws<InvalidOperationException>(() => new RsaMfaPendingProofService(null));
        Assert.Throws<InvalidOperationException>(() => new RsaMfaPendingProofService("not-a-pem"));
    }

    [Fact]
    public void Escaped_newlines_in_pem_are_accepted()
    {
        var pem = CreatePrivateKeyPem().Replace("\n", "\\n", StringComparison.Ordinal);
        var service = new RsaMfaPendingProofService(pem);
        var now = DateTimeOffset.UtcNow;
        var token = service.Issue(Guid.NewGuid(), now);
        Assert.True(service.Validate(token, now).Succeeded);
    }

    internal static string CreatePrivateKeyPem()
    {
        using var rsa = RSA.Create(2048);
        return rsa.ExportPkcs8PrivateKeyPem();
    }

    private static string CreateToken(
        RSA rsa,
        Guid employeeId,
        DateTimeOffset now,
        string audience = MfaPendingProof.Audience,
        string purpose = MfaPendingProof.Purpose)
    {
        var issuedAt = now.UtcDateTime;
        var handler = new JsonWebTokenHandler();
        return handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = MfaPendingProof.Issuer,
            Audience = audience,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, employeeId.ToString()),
                new Claim(MfaPendingProof.PurposeClaim, purpose),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            ]),
            NotBefore = issuedAt,
            IssuedAt = issuedAt,
            Expires = issuedAt.Add(IdentityDurations.MfaChallenge),
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256),
        });
    }
}
