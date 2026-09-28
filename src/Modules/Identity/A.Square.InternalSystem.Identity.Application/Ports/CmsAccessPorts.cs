using System.Net;
using A.Square.InternalSystem.Identity.Domain.CmsAccess;

namespace A.Square.InternalSystem.Identity.Application.Ports;

/// <summary>Why a redemption failed. For the internal log only; never sent to the caller.</summary>
public enum CmsTokenRedeemFailure
{
    NotFound = 0,
    Expired = 1,
    AlreadyUsed = 2,
}

public sealed record CmsTokenRedeemResult(Guid? EmployeeId, CmsTokenRedeemFailure? Failure)
{
    public bool Succeeded => EmployeeId is not null;
}

public interface ICmsOpeningTokenStore
{
    Task AddAsync(CmsOpeningToken token, CancellationToken cancellationToken);

    /// <summary>
    /// Marks the token used and returns its employee, or says why it could not. Atomic: one
    /// <c>UPDATE ... WHERE used_at IS NULL AND expires_at &gt; now</c> decides concurrent redemptions, so exactly one
    /// caller can ever succeed.
    /// </summary>
    Task<CmsTokenRedeemResult> TryRedeemAsync(string tokenHash, DateTimeOffset now, CancellationToken cancellationToken);
}

/// <summary>Writes the CMS access audit log (one stream for successes and failures).</summary>
public interface ICmsAccessAuditStore
{
    Task AddAsync(CmsAccessAuditEntry entry, CancellationToken cancellationToken);
}

/// <summary>Deployment settings for CMS access. Configuration only: never stored in the database or shown in the panel.</summary>
public interface ICmsAccessSettings
{
    /// <summary>Origin of the CMS deployment, for example <c>https://cms.example.com</c>; null when not configured.</summary>
    string? Origin { get; }

    /// <summary>
    /// Defence in depth for the verify endpoint, on top of machine-client authentication: when networks are configured,
    /// only callers inside them are answered at all.
    /// </summary>
    bool IsCallerAllowed(IPAddress? caller);
}

public interface ICmsAccessTokenIssuer
{
    string IssueCmsAccess(Guid employeeId, DateTimeOffset now, TimeSpan lifetime);
}

public interface ICmsAccessTokenValidator
{
    IdentityResult<HumanAccessPayload> Validate(string token, DateTimeOffset now);
}
