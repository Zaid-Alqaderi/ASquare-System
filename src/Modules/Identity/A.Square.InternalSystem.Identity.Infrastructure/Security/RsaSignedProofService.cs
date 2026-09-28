using System.Security.Claims;
using System.Security.Cryptography;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace A.Square.InternalSystem.Identity.Infrastructure.Security;

/// <summary>
/// RS256 proofs that only Identity issues and checks: the human access token and the activation, password-reset and
/// MFA-enrollment proofs. The MFA-login pending proof is not signed; see <see cref="MfaPendingProofService"/>.
/// </summary>
internal sealed class RsaSignedProofService :
    IHumanAccessTokenIssuer,
    IHumanAccessTokenValidator,
    ICmsAccessTokenIssuer,
    ICmsAccessTokenValidator,
    ISignedProofIssuer,
    ISignedProofValidator,
    IDisposable
{
    private readonly RSA _signingRsa;
    private readonly RSA? _validationRsa;
    private readonly RsaSecurityKey _signingKey;
    private readonly RsaSecurityKey _validationKey;
    private readonly JsonWebTokenHandler _handler = new();

    public RsaSignedProofService(string? privateKeyPem, string? publicKeyPem = null)
    {
        var privatePem = NormalizePem(privateKeyPem);
        if (privatePem.Length == 0)
        {
            throw new InvalidOperationException(
                $"{MfaPendingProof.PrivateKeyRelativePath} is missing and {MfaPendingProof.PrivateKeyConfigurationKey} is not configured.");
        }

        _signingRsa = ImportRsa(privatePem, requirePrivate: true);
        _signingKey = new RsaSecurityKey(_signingRsa);

        var publicPem = NormalizePem(publicKeyPem);
        if (publicPem.Length == 0)
        {
            _validationRsa = null;
            _validationKey = _signingKey;
            return;
        }

        _validationRsa = ImportRsa(publicPem, requirePrivate: false);
        _validationKey = new RsaSecurityKey(_validationRsa);
    }

    string IHumanAccessTokenIssuer.Issue(Guid employeeId, DateTimeOffset now) =>
        IssueCore(
            employeeId,
            now,
            IdentityProofs.HumanAccessPurpose,
            IdentityProofs.HumanAccessAudience,
            IdentityDurations.HumanAccess);

    public string IssueEmployeeActivation(Guid employeeId, Guid activationId, DateTimeOffset now)
    {
        if (activationId == Guid.Empty)
        {
            throw new ArgumentException("Activation id is required.", nameof(activationId));
        }

        return IssueCore(
            employeeId,
            now,
            IdentityProofs.EmployeeActivationPurpose,
            IdentityProofs.EmployeeActivationAudience,
            IdentityDurations.ActivationProof,
            new Claim(IdentityProofs.ActivationIdClaim, activationId.ToString()));
    }

    public string IssuePasswordReset(Guid employeeId, Guid passwordResetId, DateTimeOffset now)
    {
        if (passwordResetId == Guid.Empty)
        {
            throw new ArgumentException("Password reset id is required.", nameof(passwordResetId));
        }

        return IssueCore(
            employeeId,
            now,
            IdentityProofs.PasswordResetPurpose,
            IdentityProofs.PasswordResetAudience,
            IdentityDurations.PasswordResetProof,
            new Claim(IdentityProofs.PasswordResetIdClaim, passwordResetId.ToString()));
    }

    public string IssueMfaEnrollment(Guid employeeId, DateTimeOffset now) =>
        IssueCore(
            employeeId,
            now,
            IdentityProofs.MfaEnrollmentPurpose,
            IdentityProofs.MfaEnrollmentAudience,
            IdentityDurations.MfaEnrollment);

    IdentityResult<HumanAccessPayload> IHumanAccessTokenValidator.Validate(string token, DateTimeOffset now)
    {
        var result = ValidateCore(
            token,
            now,
            IdentityProofs.HumanAccessPurpose,
            IdentityProofs.HumanAccessAudience,
            requireActivationId: false,
            requirePasswordResetId: false,
            "The access token is invalid.",
            "The access token has expired.");
        if (!result.Succeeded)
        {
            return IdentityResult<HumanAccessPayload>.Failure(result.Error!.Code, result.Error.Message);
        }

        var jwt = new JsonWebToken(token);
        return IdentityResult<HumanAccessPayload>.Success(
            new HumanAccessPayload(
                result.Value!.EmployeeId,
                result.Value.JwtId,
                new DateTimeOffset(jwt.ValidTo, TimeSpan.Zero)));
    }

    string ICmsAccessTokenIssuer.IssueCmsAccess(Guid employeeId, DateTimeOffset now, TimeSpan lifetime) =>
        IssueCore(
            employeeId,
            now,
            IdentityProofs.CmsAccessPurpose,
            IdentityProofs.CmsAccessAudience,
            lifetime);

    IdentityResult<HumanAccessPayload> ICmsAccessTokenValidator.Validate(string token, DateTimeOffset now)
    {
        // A different purpose and audience than the human access token: a CMS token cannot pass as one, and vice versa.
        var result = ValidateCore(
            token,
            now,
            IdentityProofs.CmsAccessPurpose,
            IdentityProofs.CmsAccessAudience,
            requireActivationId: false,
            requirePasswordResetId: false,
            "The CMS access token is invalid.",
            "The CMS access token has expired.");
        if (!result.Succeeded)
        {
            return IdentityResult<HumanAccessPayload>.Failure(result.Error!.Code, result.Error.Message);
        }

        var jwt = new JsonWebToken(token);
        return IdentityResult<HumanAccessPayload>.Success(
            new HumanAccessPayload(
                result.Value!.EmployeeId,
                result.Value.JwtId,
                new DateTimeOffset(jwt.ValidTo, TimeSpan.Zero)));
    }

    public IdentityResult<SignedProofPayload> ValidateEmployeeActivation(string token, DateTimeOffset now) =>
        ValidateCore(
            token,
            now,
            IdentityProofs.EmployeeActivationPurpose,
            IdentityProofs.EmployeeActivationAudience,
            requireActivationId: true,
            requirePasswordResetId: false,
            "The activation proof is invalid.",
            "The activation proof has expired.");

    public IdentityResult<SignedProofPayload> ValidatePasswordReset(string token, DateTimeOffset now) =>
        ValidateCore(
            token,
            now,
            IdentityProofs.PasswordResetPurpose,
            IdentityProofs.PasswordResetAudience,
            requireActivationId: false,
            requirePasswordResetId: true,
            "The password reset proof is invalid.",
            "The password reset proof has expired.");

    public IdentityResult<SignedProofPayload> ValidateMfaEnrollment(string token, DateTimeOffset now) =>
        ValidateCore(
            token,
            now,
            IdentityProofs.MfaEnrollmentPurpose,
            IdentityProofs.MfaEnrollmentAudience,
            requireActivationId: false,
            requirePasswordResetId: false,
            "The MFA enrollment proof is invalid.",
            "The MFA enrollment proof has expired.");

    public void Dispose()
    {
        _signingRsa.Dispose();
        _validationRsa?.Dispose();
    }

    private string IssueCore(
        Guid employeeId,
        DateTimeOffset now,
        string purpose,
        string audience,
        TimeSpan lifetime,
        params Claim[] extraClaims)
    {
        if (employeeId == Guid.Empty)
        {
            throw new ArgumentException("Employee id is required.", nameof(employeeId));
        }

        var issuedAt = now.UtcDateTime;
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, employeeId.ToString()),
            new(MfaPendingProof.PurposeClaim, purpose),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };
        claims.AddRange(extraClaims);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = MfaPendingProof.Issuer,
            Audience = audience,
            Subject = new ClaimsIdentity(claims),
            NotBefore = issuedAt,
            IssuedAt = issuedAt,
            Expires = issuedAt.Add(lifetime),
            SigningCredentials = new SigningCredentials(_signingKey, SecurityAlgorithms.RsaSha256),
        };

        return _handler.CreateToken(descriptor);
    }

    private IdentityResult<SignedProofPayload> ValidateCore(
        string token,
        DateTimeOffset now,
        string expectedPurpose,
        string expectedAudience,
        bool requireActivationId,
        bool requirePasswordResetId,
        string invalidMessage,
        string expiredMessage)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return IdentityResult<SignedProofPayload>.Failure(IdentityErrorCodes.Unauthorized, invalidMessage);
        }

        var result = _handler.ValidateTokenAsync(token, CreateValidationParameters(now, expectedAudience))
            .GetAwaiter()
            .GetResult();
        if (!result.IsValid || result.SecurityToken is not JsonWebToken jwt)
        {
            var expired = result.Exception is SecurityTokenExpiredException
                || result.Exception is SecurityTokenInvalidLifetimeException
                || result.Exception?.InnerException is SecurityTokenExpiredException
                || result.Exception?.InnerException is SecurityTokenInvalidLifetimeException;
            return IdentityResult<SignedProofPayload>.Failure(
                expired ? IdentityErrorCodes.Expired : IdentityErrorCodes.Unauthorized,
                expired ? expiredMessage : invalidMessage);
        }

        if (!jwt.TryGetPayloadValue(MfaPendingProof.PurposeClaim, out string? purpose)
            || purpose != expectedPurpose)
        {
            return IdentityResult<SignedProofPayload>.Failure(IdentityErrorCodes.Unauthorized, invalidMessage);
        }

        if (!Guid.TryParse(jwt.Subject, out var employeeId) || employeeId == Guid.Empty)
        {
            return IdentityResult<SignedProofPayload>.Failure(IdentityErrorCodes.Unauthorized, invalidMessage);
        }

        var jwtId = jwt.Id;
        if (string.IsNullOrWhiteSpace(jwtId))
        {
            return IdentityResult<SignedProofPayload>.Failure(IdentityErrorCodes.Unauthorized, invalidMessage);
        }

        Guid? activationId = null;
        if (requireActivationId)
        {
            if (!jwt.TryGetPayloadValue(IdentityProofs.ActivationIdClaim, out string? activationIdValue)
                || !Guid.TryParse(activationIdValue, out var parsedActivationId)
                || parsedActivationId == Guid.Empty)
            {
                return IdentityResult<SignedProofPayload>.Failure(IdentityErrorCodes.Unauthorized, invalidMessage);
            }

            activationId = parsedActivationId;
        }

        Guid? passwordResetId = null;
        if (requirePasswordResetId)
        {
            if (!jwt.TryGetPayloadValue(IdentityProofs.PasswordResetIdClaim, out string? passwordResetIdValue)
                || !Guid.TryParse(passwordResetIdValue, out var parsedPasswordResetId)
                || parsedPasswordResetId == Guid.Empty)
            {
                return IdentityResult<SignedProofPayload>.Failure(IdentityErrorCodes.Unauthorized, invalidMessage);
            }

            passwordResetId = parsedPasswordResetId;
        }

        return IdentityResult<SignedProofPayload>.Success(
            new SignedProofPayload(employeeId, jwtId, expectedPurpose, activationId, passwordResetId));
    }

    private TokenValidationParameters CreateValidationParameters(DateTimeOffset now, string audience)
    {
        var utcNow = now.UtcDateTime;
        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = MfaPendingProof.Issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = _validationKey,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ClockSkew = MfaPendingProof.ClockSkew,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            LifetimeValidator = (notBefore, expires, _, parameters) =>
                IsWithinLifetime(utcNow, notBefore, expires, parameters.ClockSkew),
        };
    }

    private static bool IsWithinLifetime(
        DateTime utcNow,
        DateTime? notBefore,
        DateTime? expires,
        TimeSpan clockSkew)
    {
        if (!expires.HasValue)
        {
            return false;
        }

        if (utcNow - clockSkew >= expires.Value)
        {
            return false;
        }

        if (notBefore.HasValue && utcNow + clockSkew < notBefore.Value)
        {
            return false;
        }

        return true;
    }

    private static RSA ImportRsa(string pem, bool requirePrivate)
    {
        var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(pem);
        }
        catch (Exception exception) when (exception is CryptographicException or ArgumentException)
        {
            rsa.Dispose();
            throw new InvalidOperationException(
                requirePrivate
                    ? $"{MfaPendingProof.PrivateKeyRelativePath} is not a valid RSA PKCS#8 PEM."
                    : $"{MfaPendingProof.PublicKeyRelativePath} is not a valid RSA public PEM.",
                exception);
        }

        if (rsa.KeySize < 2048)
        {
            rsa.Dispose();
            throw new InvalidOperationException("The MFA pending proof RSA key must be at least 2048 bits.");
        }

        return rsa;
    }

    internal static string NormalizePem(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value.Trim().Replace("\\r\\n", "\n", StringComparison.Ordinal)
            .Replace("\\n", "\n", StringComparison.Ordinal);
    }
}
