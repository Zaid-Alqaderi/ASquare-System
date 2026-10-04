using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Host;

/// <summary>
/// Maps TemporaryHumanJwt / Identity subject → Org employee via identity links,
/// then loads the Org display name for Chat actors.
/// The identity comes from the authenticated principal (set by the authentication handler), so
/// HTTP and the SignalR hub take the same path and the hub never depends on the connection's
/// original HttpContext, which is gone on long-polling connections. The identity accessor is
/// only a fallback for principals that carry no subject claim.
/// </summary>
internal sealed class ChatActorResolver(
    IExternalRequestIdentityAccessor identityAccessor,
    ICurrentEmployeeContextResolver employeeResolver,
    InternalSystemDbContext database) : IChatActorResolver
{
    public async ValueTask<ChatActor?> ResolveAsync(
        System.Security.Claims.ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (principal.Identity?.IsAuthenticated is not true)
        {
            return null;
        }

        var identity = IdentityFromPrincipal(principal)
            ?? await identityAccessor.ReadAsync(cancellationToken);
        var context = await employeeResolver.ResolveAsync(identity, cancellationToken);
        if (context is null)
        {
            return null;
        }

        var displayName = await database.Employees
            .Where(employee => employee.Id == context.EmployeeId)
            .Select(employee => employee.DisplayName)
            .SingleOrDefaultAsync(cancellationToken);
        return new ChatActor(
            context.EmployeeId,
            string.IsNullOrWhiteSpace(displayName) ? "Internal user" : displayName);
    }

    private static ExternalRequestIdentity? IdentityFromPrincipal(System.Security.Claims.ClaimsPrincipal principal)
    {
        var subject = principal.FindFirst("sub")?.Value;
        var provider = principal.FindFirst("identity_provider")?.Value;
        return string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(provider)
            ? null
            : new ExternalRequestIdentity(true, provider, principal.FindFirst("tid")?.Value, subject);
    }
}
