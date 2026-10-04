using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Workers.AuthenticateWorker;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Identity.Api;

/// <summary>
/// Authenticates worker bearer tokens for the <c>/internal-api</c> surface only. It does not decide which other
/// routes exist or who may call them: routing answers 404 for unknown routes, and every mapped endpoint carries
/// explicit authorization metadata (or falls back to the deny-by-default fallback policy).
/// </summary>
public sealed class WorkerAuthenticationMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IAuthenticateWorker authenticateWorker)
    {
        if (!context.Request.Path.StartsWithSegments("/internal-api"))
        {
            await next(context);
            return;
        }

        if (!TryReadBearerToken(context.Request, out var bearerToken))
        {
            await WriteUnauthorizedAsync(context);
            return;
        }

        var result = await authenticateWorker.ExecuteAsync(bearerToken, context.RequestAborted);
        if (!result.Succeeded || result.Value is null)
        {
            await WriteUnauthorizedAsync(context);
            return;
        }

        context.Items[WorkerAuthenticationItems.WorkerId] = result.Value.WorkerId;
        context.Items[WorkerAuthenticationItems.WorkerName] = result.Value.Name;
        if (!WorkerRouteAccess.IsAllowed(result.Value.Name, context.Request.Path))
        {
            await WriteForbiddenAsync(context);
            return;
        }

        await next(context);
    }

    private static bool TryReadBearerToken(HttpRequest request, out string token)
    {
        token = string.Empty;
        var header = request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        if (!header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        token = header[prefix.Length..].Trim();
        return token.Length > 0;
    }

    private static Task WriteForbiddenAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = IdentityErrorCodes.Forbidden,
            Detail = "This worker is not authorized for this operation.",
        });
    }

    private static Task WriteUnauthorizedAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = IdentityErrorCodes.Unauthorized,
            Detail = "Worker authentication is required.",
        });
    }
}
