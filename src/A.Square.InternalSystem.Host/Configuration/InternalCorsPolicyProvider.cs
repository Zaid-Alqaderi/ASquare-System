using Microsoft.AspNetCore.Cors.Infrastructure;

namespace A.Square.InternalSystem.Host.Configuration;

/// <summary>
/// D-037 CORS: the internal-app origins may call every route; the public-site origin may call
/// <c>/api/v1/cms/*</c> only. Both allow credentials.
/// </summary>
internal sealed class InternalCorsPolicyProvider : ICorsPolicyProvider
{
    private static readonly string[] Methods = ["GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS"];

    private readonly CorsPolicy _internalPolicy;
    private readonly CorsPolicy _cmsPolicy;

    public InternalCorsPolicyProvider(IReadOnlyCollection<string> internalOrigins, IReadOnlyCollection<string> publicSiteOrigins)
    {
        _internalPolicy = Build(internalOrigins);
        _cmsPolicy = Build([.. internalOrigins, .. publicSiteOrigins]);
    }

    public static bool IsCmsPath(PathString path) => path.StartsWithSegments("/api/v1/cms", StringComparison.OrdinalIgnoreCase);

    public Task<CorsPolicy?> GetPolicyAsync(HttpContext context, string? policyName)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Task.FromResult<CorsPolicy?>(IsCmsPath(context.Request.Path) ? _cmsPolicy : _internalPolicy);
    }

    private static CorsPolicy Build(IEnumerable<string> origins) =>
        new CorsPolicyBuilder()
            .WithOrigins([.. origins])
            .WithMethods(Methods)
            .AllowAnyHeader()
            .AllowCredentials()
            .Build();
}
