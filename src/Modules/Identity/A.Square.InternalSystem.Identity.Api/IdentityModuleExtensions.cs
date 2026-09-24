using Microsoft.AspNetCore.Builder;

namespace A.Square.InternalSystem.Identity.Api;

public static class IdentityModuleExtensions
{
    public static IApplicationBuilder UseWorkerAuthentication(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.UseMiddleware<WorkerAuthenticationMiddleware>();
    }
}
