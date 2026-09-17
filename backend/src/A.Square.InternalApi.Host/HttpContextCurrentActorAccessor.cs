using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Modules.Chat.Application;

namespace A.Square.InternalApi.Host;

internal sealed class HttpContextCurrentActorAccessor(
    IHttpContextAccessor httpContextAccessor,
    IInternalAuthenticationAdapter authenticationAdapter) : ICurrentActorAccessor, IChatActorResolver
{
    public ValueTask<InternalActor?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        var principal = httpContextAccessor.HttpContext?.User;
        return principal?.Identity?.IsAuthenticated is true
            ? authenticationAdapter.ResolveActorAsync(principal, cancellationToken)
            : ValueTask.FromResult<InternalActor?>(null);
    }

    public async ValueTask<ChatActor?> ResolveAsync(
        System.Security.Claims.ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var actor = await authenticationAdapter.ResolveActorAsync(principal, cancellationToken);
        return actor is null
            ? null
            : new ChatActor(actor.TenantId, actor.ObjectId, actor.DisplayNameSnapshot ?? "Internal user");
    }
}
