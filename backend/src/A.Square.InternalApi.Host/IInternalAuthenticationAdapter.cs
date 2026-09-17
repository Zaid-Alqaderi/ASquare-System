using System.Security.Claims;
using A.Square.InternalApi.Authorization;

namespace A.Square.InternalApi.Host;

/// <summary>
/// Marker implemented by the selected authentication provider integration.
/// The Host owns no provider claims, group identifiers, tenant identifiers, or secrets.
/// </summary>
public interface IInternalAuthenticationAdapter
{
    string ProviderName { get; }

    /// <summary>
    /// Normalizes the authenticated provider identity into the trusted application actor.
    /// Missing, malformed, overage, unknown-group, or unmapped input returns <see langword="null"/>.
    /// </summary>
    ValueTask<InternalActor?> ResolveActorAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
