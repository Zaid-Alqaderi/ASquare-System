using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application.MachineClients.AuthenticateMachineClient;
using A.Square.InternalSystem.Identity.Application.MachineClients.WebsiteApiClient;
using System.Security.Cryptography;
using System.Text;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.CmsAccess;
using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.Identity.Application.CmsAccess;

/// <summary>How an opening token is made and stored. One place, so nobody swaps in a weaker source.</summary>
public static class CmsOpeningTokens
{
    /// <summary>128 bits, the minimum: raw bytes straight from the operating system's CSPRNG.</summary>
    public const int EntropyBytes = 16;

    /// <summary>Base64url, no padding: 22 characters, safe in a URL fragment.</summary>
    public static string NewRaw() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(EntropyBytes))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    /// <summary>SHA-256 of the raw value, lowercase hex. This is all that is ever stored.</summary>
    public static string Hash(string raw) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();

    /// <summary>The first eight characters of the hash: enough to correlate a log line with a row, no more.</summary>
    public static string Prefix(string hash) => hash.Length <= 8 ? hash : hash[..8];
}

public sealed record IssuedCmsOpeningToken(string Url, DateTimeOffset ExpiresAt);

public interface IIssueCmsOpeningToken
{
    /// <summary>Issues a one-time token for the signed-in employee and returns the address that redeems it on the CMS deployment.</summary>
    Task<IdentityResult<IssuedCmsOpeningToken>> ExecuteAsync(
        Guid employeeId,
        string? clientIp,
        CancellationToken cancellationToken);
}

public sealed class IssueCmsOpeningTokenHandler(
    ICmsOpeningTokenStore store,
    IIdentityUnitOfWork unitOfWork,
    ICmsAccessSettings settings,
    IEmployeeDirectory employees,
    TimeProvider timeProvider) : IIssueCmsOpeningToken
{
    public async Task<IdentityResult<IssuedCmsOpeningToken>> ExecuteAsync(
        Guid employeeId,
        string? clientIp,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(settings.Origin))
        {
            return IdentityResult<IssuedCmsOpeningToken>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "CMS access is not configured on this server.");
        }

        var employee = await employees.GetByIdAsync(employeeId, cancellationToken);
        if (employee is null || employee.Status != EmploymentStatus.Active)
        {
            return IdentityResult<IssuedCmsOpeningToken>.Failure(IdentityErrorCodes.Unauthorized, "Sign in again.");
        }

        var raw = CmsOpeningTokens.NewRaw();
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.Add(IdentityDurations.CmsOpeningToken);
        await store.AddAsync(
            new CmsOpeningToken
            {
                Id = Guid.NewGuid(),
                TokenHash = CmsOpeningTokens.Hash(raw),
                EmployeeId = employeeId,
                IssuedAt = now,
                ExpiresAt = expiresAt,
                IssuedIp = clientIp,
            },
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return IdentityResult<IssuedCmsOpeningToken>.Success(
            // The token rides in the URL fragment: browsers never send a fragment to a server, so it stays out of access
            // logs, CDN logs and Referer headers. The CMS page reads it and POSTs it in a body.
            new IssuedCmsOpeningToken($"{settings.Origin}/cms-access#token={raw}", expiresAt));
    }
}

/// <summary>What the CMS deployment gets for a valid opening token.</summary>
public sealed record RedeemedCmsAccess(Guid EmployeeId, string Name, string AccessToken, DateTimeOffset ExpiresAt);

/// <summary>Where a verify call came from, for the audit log.</summary>
public sealed record CmsVerifyCaller(string ClientId, string ClientSecret, string? VisitorIp, string? CallerIp);

public interface IRedeemCmsOpeningToken
{
    /// <summary>
    /// Server-to-server: authenticates the calling machine client, then redeems the token. Every failure looks the same
    /// to the caller, so the response never says whether a token was unknown, expired or already used. The audit log
    /// records the real reason, and every success.
    /// </summary>
    Task<IdentityResult<RedeemedCmsAccess>> ExecuteAsync(
        CmsVerifyCaller caller,
        string token,
        CancellationToken cancellationToken);
}

public sealed class RedeemCmsOpeningTokenHandler(
    IAuthenticateMachineClient authenticate,
    ICmsOpeningTokenStore store,
    ICmsAccessAuditStore audit,
    IIdentityUnitOfWork unitOfWork,
    IEmployeeDirectory employees,
    ICmsAccessTokenIssuer accessTokens,
    TimeProvider timeProvider) : IRedeemCmsOpeningToken
{
    private const int MaxTokenLength = 256;

    public async Task<IdentityResult<RedeemedCmsAccess>> ExecuteAsync(
        CmsVerifyCaller caller,
        string token,
        CancellationToken cancellationToken)
    {
        // Only the public site's own client may redeem: any other machine client is refused like a bad credential.
        // A rejected caller is not a token event and never touches the audit log (the endpoint logs it as a warning).
        if (!string.Equals(caller.ClientId, ManageWebsiteApiClientHandler.ClientId, StringComparison.Ordinal))
        {
            return Denied();
        }

        var authenticated = await authenticate.ExecuteAsync(
            new AuthenticateMachineClientCommand(caller.ClientId, caller.ClientSecret),
            cancellationToken);
        if (!authenticated.Succeeded)
        {
            return Denied();
        }

        var now = timeProvider.GetUtcNow();
        var hash = CmsOpeningTokens.Hash(string.IsNullOrEmpty(token) || token.Length > MaxTokenLength ? string.Empty : token);
        var attempt = string.IsNullOrWhiteSpace(token) || token.Length > MaxTokenLength
            ? new CmsTokenRedeemResult(null, CmsTokenRedeemFailure.NotFound)
            : await store.TryRedeemAsync(hash, now, cancellationToken);

        if (!attempt.Succeeded)
        {
            await RecordAsync(CmsAccessOutcomes.Failure, null, hash, caller, now, Reason(attempt.Failure), cancellationToken);
            return Denied();
        }

        var employee = await employees.GetByIdAsync(attempt.EmployeeId!.Value, cancellationToken);
        if (employee is null || employee.Status != EmploymentStatus.Active)
        {
            // The token was valid but its owner can no longer sign in: treated as "no such token" from the outside.
            await RecordAsync(CmsAccessOutcomes.Failure, null, hash, caller, now, CmsAccessFailureReasons.NotFound, cancellationToken);
            return Denied();
        }

        await RecordAsync(CmsAccessOutcomes.Success, employee.EmployeeId, hash, caller, now, null, cancellationToken);
        var lifetime = IdentityDurations.CmsAccess;
        return IdentityResult<RedeemedCmsAccess>.Success(
            new RedeemedCmsAccess(
                employee.EmployeeId,
                employee.DisplayName,
                accessTokens.IssueCmsAccess(employee.EmployeeId, now, lifetime),
                now.Add(lifetime)));
    }

    private async Task RecordAsync(
        string outcome,
        Guid? employeeId,
        string hash,
        CmsVerifyCaller caller,
        DateTimeOffset now,
        string? reason,
        CancellationToken cancellationToken)
    {
        await audit.AddAsync(
            new CmsAccessAuditEntry
            {
                Id = Guid.NewGuid(),
                OccurredAt = now,
                Outcome = outcome,
                EmployeeId = employeeId,
                TokenHashPrefix = CmsOpeningTokens.Prefix(hash),
                SourceIp = caller.VisitorIp ?? caller.CallerIp,
                CallerIp = caller.CallerIp,
                FailureReason = reason,
            },
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static string Reason(CmsTokenRedeemFailure? failure) => failure switch
    {
        CmsTokenRedeemFailure.Expired => CmsAccessFailureReasons.Expired,
        CmsTokenRedeemFailure.AlreadyUsed => CmsAccessFailureReasons.AlreadyUsed,
        _ => CmsAccessFailureReasons.NotFound,
    };

    private static IdentityResult<RedeemedCmsAccess> Denied() =>
        IdentityResult<RedeemedCmsAccess>.Failure(IdentityErrorCodes.Unauthorized, "CMS access denied.");
}

/// <summary>What Express gets when a CMS browser credential is still valid for page access.</summary>
public sealed record ValidatedCmsAccess(Guid EmployeeId);

public interface IValidateCmsAccessCredential
{
    /// <summary>
    /// Server-to-server: authenticates the calling machine client, validates the CMS access JWT (expiry/signature),
    /// then re-checks that the named employee is still Active and allowed CMS. Every failure looks the same.
    /// </summary>
    Task<IdentityResult<ValidatedCmsAccess>> ExecuteAsync(
        string clientId,
        string clientSecret,
        string accessToken,
        CancellationToken cancellationToken);
}

public sealed class ValidateCmsAccessCredentialHandler(
    IAuthenticateMachineClient authenticate,
    ICmsAccessTokenValidator accessTokens,
    ICurrentEmployeeContextResolver employeeResolver,
    TimeProvider timeProvider) : IValidateCmsAccessCredential
{
    private const int MaxTokenLength = 8_192;

    public async Task<IdentityResult<ValidatedCmsAccess>> ExecuteAsync(
        string clientId,
        string clientSecret,
        string accessToken,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(clientId, ManageWebsiteApiClientHandler.ClientId, StringComparison.Ordinal))
        {
            return Denied();
        }

        var authenticated = await authenticate.ExecuteAsync(
            new AuthenticateMachineClientCommand(clientId, clientSecret),
            cancellationToken);
        if (!authenticated.Succeeded)
        {
            return Denied();
        }

        if (string.IsNullOrWhiteSpace(accessToken) || accessToken.Length > MaxTokenLength)
        {
            return Denied();
        }

        var validated = accessTokens.Validate(accessToken, timeProvider.GetUtcNow());
        if (!validated.Succeeded || validated.Value is null)
        {
            return Denied();
        }

        var identity = new ExternalRequestIdentity(
            true,
            HumanAccess.TemporaryProvider,
            null,
            validated.Value.EmployeeId.ToString("D"));
        var employee = await employeeResolver.ResolveAsync(identity, cancellationToken);
        if (employee is null || !CmsContentAccess.CanAccessWebsiteContent(employee))
        {
            return Denied();
        }

        return IdentityResult<ValidatedCmsAccess>.Success(new ValidatedCmsAccess(employee.EmployeeId));
    }

    private static IdentityResult<ValidatedCmsAccess> Denied() =>
        IdentityResult<ValidatedCmsAccess>.Failure(IdentityErrorCodes.Unauthorized, "CMS access denied.");
}
