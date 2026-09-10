using System.Security.Claims;
using System.Security.Cryptography;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace A.Square.InternalSystem.Identity.Infrastructure.Security;

internal sealed class RsaMfaPendingProofService : IMfaPendingProofIssuer, IMfaPendingProofValidator, IDisposable
{
    private readonly RSA _signingRsa;
    private readonly RSA? _validationRsa;
    private readonly RsaSecurityKey _signingKey;
    private readonly RsaSecurityKey _validationKey;
    private readonly JsonWebTokenHandler _handler = new();

    public RsaMfaPendingProofService(string? privateKeyPem, string? publicKeyPem = null)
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

    public string Issue(Guid employeeId, DateTimeOffset now)
    {
        if (employeeId == Guid.Empty)
        {
            throw new ArgumentException("Employee id is required.", nameof(employeeId));
        }

        var issuedAt = now.UtcDateTime;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = MfaPendingProof.Issuer,
            Audience = MfaPendingProof.Audience,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, employeeId.ToString()),
                new Claim(MfaPendingProof.PurposeClaim, MfaPendingProof.Purpose),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            ]),
            NotBefore = issuedAt,
            IssuedAt = issuedAt,
            Expires = issuedAt.Add(IdentityDurations.MfaChallenge),
            SigningCredentials = new SigningCredentials(_signingKey, SecurityAlgorithms.RsaSha256),
        };

        return _handler.CreateToken(descriptor);
    }

    public IdentityResult<MfaPendingProofPayload> Validate(string token, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return IdentityResult<MfaPendingProofPayload>.Failure(
                IdentityErrorCodes.Unauthorized,
                "The MFA pending proof is invalid.");
        }

        var result = _handler.ValidateTokenAsync(token, CreateValidationParameters(now)).GetAwaiter().GetResult();
        if (!result.IsValid || result.SecurityToken is not JsonWebToken jwt)
        {
            var expired = result.Exception is SecurityTokenExpiredException
                || result.Exception is SecurityTokenInvalidLifetimeException
                || result.Exception?.InnerException is SecurityTokenExpiredException
                || result.Exception?.InnerException is SecurityTokenInvalidLifetimeException;
            return IdentityResult<MfaPendingProofPayload>.Failure(
                expired ? IdentityErrorCodes.Expired : IdentityErrorCodes.Unauthorized,
                expired ? "The MFA pending proof has expired." : "The MFA pending proof is invalid.");
        }

        if (!jwt.TryGetPayloadValue(MfaPendingProof.PurposeClaim, out string? purpose)
            || purpose != MfaPendingProof.Purpose)
        {
            return IdentityResult<MfaPendingProofPayload>.Failure(
                IdentityErrorCodes.Unauthorized,
                "The MFA pending proof is invalid.");
        }

        if (!Guid.TryParse(jwt.Subject, out var employeeId) || employeeId == Guid.Empty)
        {
            return IdentityResult<MfaPendingProofPayload>.Failure(
                IdentityErrorCodes.Unauthorized,
                "The MFA pending proof is invalid.");
        }

        var jwtId = jwt.Id;
        if (string.IsNullOrWhiteSpace(jwtId))
        {
            return IdentityResult<MfaPendingProofPayload>.Failure(
                IdentityErrorCodes.Unauthorized,
                "The MFA pending proof is invalid.");
        }

        return IdentityResult<MfaPendingProofPayload>.Success(new MfaPendingProofPayload(employeeId, jwtId));
    }

    public void Dispose()
    {
        _signingRsa.Dispose();
        _validationRsa?.Dispose();
    }

    private TokenValidationParameters CreateValidationParameters(DateTimeOffset now)
    {
        var utcNow = now.UtcDateTime;
        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = MfaPendingProof.Issuer,
            ValidateAudience = true,
            ValidAudience = MfaPendingProof.Audience,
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
