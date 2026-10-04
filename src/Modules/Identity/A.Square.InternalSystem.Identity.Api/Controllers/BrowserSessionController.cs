using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Employees.GetCurrentEmployee;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Application.Sessions.EndBrowserSession;
using A.Square.InternalSystem.Identity.Application.Sessions.EstablishBrowserSession;
using A.Square.InternalSystem.Identity.Application.Sessions.RefreshSession;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1")]
public sealed class BrowserSessionController(
    IEstablishBrowserSession establishSession,
    IEndBrowserSession endSession,
    IRefreshSession refreshSession,
    IGetCurrentEmployee getCurrentEmployee,
    IHumanAccessTokenValidator accessTokens,
    TimeProvider timeProvider,
    IHostEnvironment environment) : ControllerBase
{
    // D-037: the refresh cookie is sent to the refresh route only, never to the rest of the API.
    private const string RefreshRoute = "session/refresh";
    private const string RefreshCookiePath = "/api/v1/" + RefreshRoute;

    [HttpPost("session/establish")]
    public async Task<IActionResult> EstablishAsync(
        EstablishBrowserSessionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await establishSession.ExecuteAsync(
            new EstablishBrowserSessionCommand(request.AccessToken, request.RefreshToken),
            cancellationToken);
        if (!result.Succeeded)
        {
            return this.From(result);
        }

        AppendSessionCookies(request.AccessToken, request.RefreshToken);
        return NoContent();
    }

    [HttpPost(RefreshRoute)]
    public async Task<IActionResult> RefreshAsync(CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(HumanAccess.RefreshCookieName, out var refreshToken);
        var result = await refreshSession.ExecuteAsync(
            new RefreshSessionCommand(refreshToken ?? string.Empty),
            cancellationToken);
        if (!result.Succeeded || result.Value is null)
        {
            // A refresh token that cannot be used again must not linger in the browser.
            DeleteSessionCookies();
            return this.From(result);
        }

        AppendSessionCookies(result.Value.AccessToken, result.Value.RefreshToken);
        return NoContent();
    }

    [HttpPost("session/logout")]
    public async Task<IActionResult> LogoutAsync(CancellationToken cancellationToken)
    {
        // The refresh cookie is scoped to the refresh route, so it normally does not reach this route; the access
        // cookie (Path=/) says whose sessions to end instead.
        Request.Cookies.TryGetValue(HumanAccess.RefreshCookieName, out var refreshToken);
        Guid? employeeId = null;
        if (Request.Cookies.TryGetValue(HumanAccess.AccessCookieName, out var accessToken)
            && !string.IsNullOrWhiteSpace(accessToken))
        {
            var access = accessTokens.Validate(accessToken, timeProvider.GetUtcNow());
            employeeId = access.Succeeded ? access.Value?.EmployeeId : null;
        }

        var result = await endSession.ExecuteAsync(
            new EndBrowserSessionCommand(refreshToken, employeeId),
            cancellationToken);
        DeleteSessionCookies();
        return this.From(result);
    }

    [HttpGet("me")]
    public async Task<IActionResult> MeAsync(CancellationToken cancellationToken)
    {
        if (!Request.Cookies.TryGetValue(HumanAccess.AccessCookieName, out var accessToken)
            || string.IsNullOrWhiteSpace(accessToken))
        {
            return UnauthorizedCurrentEmployee();
        }

        var access = accessTokens.Validate(accessToken, timeProvider.GetUtcNow());
        if (!access.Succeeded || access.Value is null)
        {
            return UnauthorizedCurrentEmployee();
        }

        return this.FromCurrentEmployee(await getCurrentEmployee.ExecuteAsync(access.Value.EmployeeId, cancellationToken));
    }

    private void AppendSessionCookies(string accessToken, string refreshToken)
    {
        var secure = UseSecureCookies;
        Response.Cookies.Append(
            HumanAccess.AccessCookieName,
            accessToken,
            CreateCookieOptions(IdentityDurations.HumanAccess, secure, "/"));
        Response.Cookies.Append(
            HumanAccess.RefreshCookieName,
            refreshToken,
            CreateCookieOptions(IdentityDurations.Session, secure, RefreshCookiePath));
    }

    // The Host sits behind a TLS-terminating proxy, so Request.IsHttps is false in production. Outside Development the
    // API is only ever reached over HTTPS, so the cookies are always Secure.
    private bool UseSecureCookies => Request.IsHttps || !environment.IsDevelopment();

    private void DeleteSessionCookies()
    {
        // Written as raw headers: Response.Cookies keeps one Set-Cookie per cookie name, which would drop the
        // route-scoped refresh deletion in favour of the Path=/ one and leave the scoped cookie in the browser.
        ExpireCookie(HumanAccess.AccessCookieName, "/");
        ExpireCookie(HumanAccess.RefreshCookieName, RefreshCookiePath);
        // Sessions established before the refresh cookie was route-scoped still hold one at Path=/.
        ExpireCookie(HumanAccess.RefreshCookieName, "/");
    }

    private void ExpireCookie(string name, string path) =>
        Response.Headers.Append(
            Microsoft.Net.Http.Headers.HeaderNames.SetCookie,
            $"{name}=; expires=Thu, 01 Jan 1970 00:00:00 GMT; max-age=0; path={path}; samesite=lax; httponly"
            + (UseSecureCookies ? "; secure" : string.Empty));

    private static CookieOptions CreateCookieOptions(TimeSpan lifetime, bool secure, string path) =>
        new()
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Path = path,
            MaxAge = lifetime,
        };

    private ObjectResult UnauthorizedCurrentEmployee() =>
        Problem(
            detail: "Authentication is required.",
            statusCode: StatusCodes.Status401Unauthorized,
            title: IdentityErrorCodes.Unauthorized);
}
