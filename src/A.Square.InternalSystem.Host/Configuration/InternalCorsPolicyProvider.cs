using Microsoft.AspNetCore.Cors.Infrastructure;

namespace A.Square.InternalSystem.Host.Configuration;

/// <summary>
/// D-037 CORS: the internal-app origins may call every route; the public-site origin may call
/// <c>/api/v1/cms/*</c> only. Both allow credentials.
/// </summary>
internal sealed class InternalCorsPolicyProvider : ICorsPolicyProvider
{
    private static readonly string[] Methods = ["GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS"];

    // Response headers the browser app must be able to read cross-origin: X-Activation-Email is set on a hire,
    // Retry-After tells the client how long a 429 (chat send/upload windows) lasts, and Content-Disposition carries a
    // download's file name. None of these are CORS-safelisted, so without this JS cannot see them.
    private static readonly string[] ExposedHeaders =
        ["X-Activation-Email", "X-Correlation-Id", "Retry-After", "Content-Disposition"];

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
            .WithExposedHeaders(ExposedHeaders)
            .AllowCredentials()
            .Build();
}
