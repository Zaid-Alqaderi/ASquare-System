using System.Security.Claims;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.CmsAccess;
using A.Square.InternalSystem.Identity.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

public sealed record CmsAccessResponse(string Url, DateTimeOffset ExpiresAt);

/// <summary>
/// Main Website panel: "Open CMS". Issues a one-time, 60-second token for an authorized employee and returns the address
/// that redeems it on the CMS deployment. The address is for the browser to open, never to display or store.
/// Authorization matches frontend <c>canAccessCms</c> (CEO, global Administration, Cms.Edit, or Cms.Publish).
/// </summary>
[Authorize]
[ServiceFilter(typeof(CmsAccessAuthorizationFilter))]
[ApiController]
[Route("api/internal/v1/website/cms-access")]
public sealed class CmsAccessController(IIssueCmsOpeningToken issue) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting(CmsAccessRateLimitingPolicyNames.Issue)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> PostAsync(CancellationToken cancellationToken)
    {
        // Current user only: the id comes from the validated access token, never from the request.
        if (!Guid.TryParse(User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier), out var employeeId))
        {
            return Unauthorized();
        }

        var result = await issue.ExecuteAsync(
            employeeId,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);
        if (!result.Succeeded)
        {
            return result.Error!.Code == IdentityErrorCodes.InvalidRequest
                ? Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "ASQ-CMS-NOT-CONFIGURED", detail: result.Error.Message)
                : Problem(statusCode: StatusCodes.Status401Unauthorized, title: "ASQ-UNAUTHORIZED", detail: result.Error.Message);
        }

        return Ok(new CmsAccessResponse(result.Value!.Url, result.Value.ExpiresAt));
    }
}

public sealed record VerifyCmsTokenRequest(string? Token);

public sealed record VerifyCmsTokenResponse(Guid UserId, string Name, string AccessToken, DateTimeOffset ExpiresAt);

public sealed record ValidateCmsTokenRequest(string? AccessToken);

public sealed record ValidateCmsTokenResponse(bool Valid, Guid EmployeeId);

/// <summary>
/// Server-to-server only: the CMS deployment's BFF redeems an opening token here, and later asks whether a CMS browser
/// credential is still valid for page access. Never for browsers. Layers: only the configured networks are answered at
/// all, the caller must authenticate as the public site's machine client, and every failure gives the same answer.
/// </summary>
[AllowAnonymous]
[ApiController]
[Route("internal/v1/cms-tokens")]
public sealed class CmsTokensController(
    IRedeemCmsOpeningToken redeem,
    IValidateCmsAccessCredential validate,
    ICmsAccessSettings settings,
    ILogger<CmsTokensController> logger) : ControllerBase
{
    [HttpPost("verify")]
    [EnableRateLimiting(CmsAccessRateLimitingPolicyNames.Verify)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> VerifyAsync(
        [FromBody] VerifyCmsTokenRequest? body,
        [FromHeader(Name = "X-Client-Id")] string? clientId,
        [FromHeader(Name = "X-Client-Secret")] string? clientSecret,
        [FromHeader(Name = "X-ASQ-Client-IP")] string? visitorIp,
        CancellationToken cancellationToken)
    {
        var callerIp = HttpContext.Connection.RemoteIpAddress;
        if (!settings.IsCallerAllowed(callerIp))
        {
            // Outside the internal network the endpoint does not even admit to existing.
            logger.LogWarning("CMS token verify refused for a caller outside the allowed networks ({CallerIp}).", callerIp);
            return NotFound();
        }

        var result = await redeem.ExecuteAsync(
            new CmsVerifyCaller(
                clientId ?? string.Empty,
                clientSecret ?? string.Empty,
                System.Net.IPAddress.TryParse(visitorIp, out var visitor) ? visitor.ToString() : null,
                callerIp?.ToString()),
            body?.Token ?? string.Empty,
            cancellationToken);
        if (!result.Succeeded)
        {
            // Same response for every failure (the audit log holds the real reason).
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "ASQ-CMS-ACCESS-DENIED");
        }

        var access = result.Value!;
        logger.LogInformation("CMS opened by employee {EmployeeId}.", access.EmployeeId);
        return Ok(new VerifyCmsTokenResponse(access.EmployeeId, access.Name, access.AccessToken, access.ExpiresAt));
    }

    /// <summary>
    /// Express asks here whether the HttpOnly <c>asq_cms</c> credential (the CMS access JWT) is still valid for the
    /// employee. Express enforces; this Host remains the authority.
    /// </summary>
    [HttpPost("validate")]
    [EnableRateLimiting(CmsAccessRateLimitingPolicyNames.Validate)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> ValidateAsync(
        [FromBody] ValidateCmsTokenRequest? body,
        [FromHeader(Name = "X-Client-Id")] string? clientId,
        [FromHeader(Name = "X-Client-Secret")] string? clientSecret,
        CancellationToken cancellationToken)
    {
        var callerIp = HttpContext.Connection.RemoteIpAddress;
        if (!settings.IsCallerAllowed(callerIp))
        {
            logger.LogWarning("CMS token validate refused for a caller outside the allowed networks ({CallerIp}).", callerIp);
            return NotFound();
        }

        var result = await validate.ExecuteAsync(
            clientId ?? string.Empty,
            clientSecret ?? string.Empty,
            body?.AccessToken ?? string.Empty,
            cancellationToken);
        if (!result.Succeeded)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "ASQ-CMS-ACCESS-DENIED");
        }

        return Ok(new ValidateCmsTokenResponse(true, result.Value!.EmployeeId));
    }
}
