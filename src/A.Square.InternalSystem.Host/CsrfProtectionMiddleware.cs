using System.Net.Http.Headers;
using System.Text.RegularExpressions;

namespace A.Square.InternalSystem.Host;

/// <summary>
/// D-037 CSRF defence for cookie-authenticated browser calls. Every state-changing request must carry
/// <c>X-Requested-With: fetch</c> (a non-simple header, so a cross-origin call needs a CORS preflight) and,
/// when it has a body, <c>Content-Type: application/json</c> (multipart only on upload routes).
/// Rejections: 400 for a missing/incorrect header, 415 for an unsupported content type.
/// </summary>
internal sealed partial class CsrfProtectionMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Requested-With";
    public const string HeaderValue = "fetch";

    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        if (!IsStateChanging(request.Method) || IsExempt(request.Path))
        {
            await next(context);
            return;
        }

        if (!string.Equals(request.Headers[HeaderName].ToString(), HeaderValue, StringComparison.OrdinalIgnoreCase))
        {
            await Reject(context, StatusCodes.Status400BadRequest, "CSRF header is required.",
                $"State-changing requests must send '{HeaderName}: {HeaderValue}'.");
            return;
        }

        if (HasBody(request) && !IsRawUploadRoute(request.Path) && !IsAcceptedContentType(request))
        {
            await Reject(context, StatusCodes.Status415UnsupportedMediaType, "Unsupported content type.",
                IsUploadRoute(request.Path)
                    ? "This route accepts 'application/json' or 'multipart/form-data'."
                    : "State-changing requests must use 'application/json'.");
            return;
        }

        await next(context);
    }

    private static bool IsStateChanging(string method) =>
        !HttpMethods.IsGet(method)
        && !HttpMethods.IsHead(method)
        && !HttpMethods.IsOptions(method)
        && !HttpMethods.IsTrace(method);

    /// <summary>
    /// <c>/internal-api/*</c> are worker/machine routes authenticated by bearer credentials (never cookies), and
    /// <c>/hubs/*</c> is SignalR, which authenticates with a bearer token; neither is exposed to CSRF.
    /// </summary>
    private static bool IsExempt(PathString path) =>
        path.StartsWithSegments("/internal-api", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase);

    private static bool HasBody(HttpRequest request) =>
        request.ContentLength is > 0
        || !string.IsNullOrEmpty(request.ContentType)
        || request.Headers.ContainsKey("Transfer-Encoding");

    private static bool IsAcceptedContentType(HttpRequest request)
    {
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var contentType) || contentType.MediaType is null)
        {
            return false;
        }

        return string.Equals(contentType.MediaType, "application/json", StringComparison.OrdinalIgnoreCase)
            || (string.Equals(contentType.MediaType, "multipart/form-data", StringComparison.OrdinalIgnoreCase)
                && IsUploadRoute(request.Path));
    }

    internal static bool IsUploadRoute(PathString path) =>
        IsRawUploadRoute(path) || UploadRoutes().IsMatch(path.Value ?? string.Empty);

    /// <summary>
    /// Chat attachments and group pictures are raw-body uploads: the body is the file itself (with its own media
    /// type), so no JSON/multipart content-type rule applies. The CSRF header still does. (Attachments carry their
    /// name in <c>X-ASQ-File-Name</c>; a group picture needs no separate name.)
    /// </summary>
    internal static bool IsRawUploadRoute(PathString path) =>
        ChatAttachmentRoute().IsMatch(path.Value ?? string.Empty)
        || ChatGroupPictureRoute().IsMatch(path.Value ?? string.Empty);

    [GeneratedRegex(
        "^/api/internal/v1/chat/conversations/[0-9a-f-]{36}/attachments/?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChatAttachmentRoute();

    [GeneratedRegex(
        "^/api/internal/v1/chat/conversations/[0-9a-f-]{36}/picture/?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChatGroupPictureRoute();

    // Files repository upload/replace, the caller's own avatar and the public submission forms with file parts (multipart).
    [GeneratedRegex(
        "^/api/(?:v1/files(?:/[0-9a-f-]{36}/replace)?"
        + "|v1/reports/[0-9a-f-]{36}/attachments"
        + "|v1/profiles/me/avatar"
        + "|v1/service-requests"
        + "|v1/career-opportunities/[^/]+/applications)/?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UploadRoutes();

    private static Task Reject(HttpContext context, int status, string title, string detail) =>
        Results.Problem(statusCode: status, title: title, detail: detail).ExecuteAsync(context);
}

internal static class CsrfProtectionApplicationBuilderExtensions
{
    public static IApplicationBuilder UseCsrfProtection(this IApplicationBuilder app) =>
        app.UseMiddleware<CsrfProtectionMiddleware>();
}
