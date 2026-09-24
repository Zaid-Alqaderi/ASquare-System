using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Workers.AuthenticateWorker;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Identity.Api;

public sealed class WorkerAuthenticationMiddleware(RequestDelegate next, IHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context, IAuthenticateWorker authenticateWorker)
    {
        if (context.Request.Path.StartsWithSegments("/health"))
        {
            await next(context);
            return;
        }

        if (context.Request.Path.StartsWithSegments("/api/v1"))
        {
            if (IsTemporaryBrowserAuthPath(context.Request.Path)
                || (environment.IsDevelopment() && IsDevelopmentOnboardingPath(context.Request.Path))
                || (HttpMethods.IsGet(context.Request.Method) && IsPublicWebsiteGetPath(context.Request.Path))
                || (HttpMethods.IsPost(context.Request.Method) && IsPublicWebsitePostPath(context.Request.Path)))
            {
                await next(context);
                return;
            }

            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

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

    private static bool IsTemporaryBrowserAuthPath(PathString path)
    {
        var value = path.Value;
        return string.Equals(value, "/api/v1/session/establish", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "/api/v1/session/logout", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "/api/v1/me", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/api/v1/cms");
    }

    private static bool IsDevelopmentOnboardingPath(PathString path) =>
        path.StartsWithSegments("/api/v1/employees")
        || path.StartsWithSegments("/api/v1/activation");

    private static bool IsPublicWebsiteGetPath(PathString path)
    {
        var value = path.Value;
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        return string.Equals(value, "/api/v1/site", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "/api/v1/home", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "/api/v1/contact", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "/api/v1/submission-settings", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "/api/v1/departments", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/api/v1/departments")
            || string.Equals(value, "/api/v1/career-opportunities", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/api/v1/career-opportunities")
            || path.StartsWithSegments("/api/v1/legal-documents")
            || string.Equals(value, "/api/v1/meeting-bookings/availability", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPublicWebsitePostPath(PathString path)
    {
        var value = path.Value;
        if (string.Equals(value, "/api/v1/meeting-bookings", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "/api/v1/service-requests", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // POST /api/v1/career-opportunities/{slug}/applications
        return value is not null
            && value.StartsWith("/api/v1/career-opportunities/", StringComparison.OrdinalIgnoreCase)
            && value.EndsWith("/applications", StringComparison.OrdinalIgnoreCase);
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
