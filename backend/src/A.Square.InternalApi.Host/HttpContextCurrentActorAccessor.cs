using A.Square.InternalApi.Authorization;

namespace A.Square.InternalApi.Host;

internal sealed class HttpContextCurrentActorAccessor(
    IHttpContextAccessor httpContextAccessor,
    IInternalAuthenticationAdapter authenticationAdapter) : ICurrentActorAccessor
{
    public ValueTask<InternalActor?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        var principal = httpContextAccessor.HttpContext?.User;
        return principal?.Identity?.IsAuthenticated is true
            ? authenticationAdapter.ResolveActorAsync(principal, cancellationToken)
            : ValueTask.FromResult<InternalActor?>(null);
    }
}
