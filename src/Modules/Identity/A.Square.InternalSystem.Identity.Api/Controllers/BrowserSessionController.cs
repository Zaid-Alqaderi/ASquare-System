using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Employees.GetCurrentEmployee;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Application.Sessions.EndBrowserSession;
using A.Square.InternalSystem.Identity.Application.Sessions.EstablishBrowserSession;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1")]
public sealed class BrowserSessionController(
    IEstablishBrowserSession establishSession,
    IEndBrowserSession endSession,
    IGetCurrentEmployee getCurrentEmployee,
    IHumanAccessTokenValidator accessTokens,
    TimeProvider timeProvider) : ControllerBase
{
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

    [HttpPost("session/logout")]
    public async Task<IActionResult> LogoutAsync(CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(HumanAccess.RefreshCookieName, out var refreshToken);
        var result = await endSession.ExecuteAsync(
            new EndBrowserSessionCommand(refreshToken),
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
        var secure = Request.IsHttps;
        Response.Cookies.Append(
            HumanAccess.AccessCookieName,
            accessToken,
            CreateCookieOptions(IdentityDurations.HumanAccess, secure));
        Response.Cookies.Append(
            HumanAccess.RefreshCookieName,
            refreshToken,
            CreateCookieOptions(IdentityDurations.Session, secure));
    }

    private void DeleteSessionCookies()
    {
        var options = new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/",
        };
        Response.Cookies.Delete(HumanAccess.AccessCookieName, options);
        Response.Cookies.Delete(HumanAccess.RefreshCookieName, options);
    }

    private static CookieOptions CreateCookieOptions(TimeSpan lifetime, bool secure) =>
        new()
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = lifetime,
        };

    private ObjectResult UnauthorizedCurrentEmployee() =>
        Problem(
            detail: "Authentication is required.",
            statusCode: StatusCodes.Status401Unauthorized,
            title: IdentityErrorCodes.Unauthorized);
}
