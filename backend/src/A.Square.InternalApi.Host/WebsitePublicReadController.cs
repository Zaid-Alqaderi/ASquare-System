using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.WebsiteIntegration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalApi.Host;

[ApiController]
[Route("api/internal/v1/website")]
public sealed class WebsitePublicReadController(IWebsitePublicReadClient website) : ControllerBase
{
    [HttpGet("site")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public async Task<IActionResult> Site(CancellationToken cancellationToken) =>
        ToActionResult(await website.GetSiteAsync(cancellationToken));

    [HttpGet("departments")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public async Task<IActionResult> Departments(CancellationToken cancellationToken) =>
        ToActionResult(await website.GetDepartmentsAsync(cancellationToken));

    [HttpGet("departments/{slug}")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public async Task<IActionResult> Department(string slug, CancellationToken cancellationToken) =>
        ToActionResult(await website.GetDepartmentAsync(slug, cancellationToken));

    [HttpGet("services")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public async Task<IActionResult> Services([FromQuery] string? department, CancellationToken cancellationToken) =>
        ToActionResult(await website.GetServicesAsync(department, cancellationToken));

    [HttpGet("career-opportunities")]
    [Authorize(Policy = InternalCapabilities.CareerOpportunityManage)]
    public async Task<IActionResult> CareerOpportunities(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        [FromQuery] string? department = null,
        [FromQuery] string? engagementType = null,
        CancellationToken cancellationToken = default) =>
        ToActionResult(await website.GetCareerOpportunitiesAsync(page, pageSize, department, engagementType, cancellationToken));

    [HttpGet("career-opportunities/{slug}")]
    [Authorize(Policy = InternalCapabilities.CareerOpportunityManage)]
    public async Task<IActionResult> CareerOpportunity(string slug, CancellationToken cancellationToken) =>
        ToActionResult(await website.GetCareerOpportunityAsync(slug, cancellationToken));

    [HttpGet("portfolio")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public async Task<IActionResult> Portfolio(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        [FromQuery] string? department = null,
        [FromQuery] bool? featured = null,
        CancellationToken cancellationToken = default) =>
        ToActionResult(await website.GetPortfolioAsync(page, pageSize, department, featured, cancellationToken));

    [HttpGet("submission-settings")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public async Task<IActionResult> SubmissionSettings(CancellationToken cancellationToken) =>
        ToActionResult(await website.GetSubmissionSettingsAsync(cancellationToken));

    private IActionResult ToActionResult<T>(WebsiteApiResponse<T> result) => result.Outcome switch
    {
        WebsiteApiOutcome.Success => Ok(result.Value),
        WebsiteApiOutcome.NotFound => Problem(statusCode: StatusCodes.Status404NotFound, title: result.ErrorCode),
        WebsiteApiOutcome.Validation => Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode),
        WebsiteApiOutcome.Conflict => Problem(statusCode: StatusCodes.Status409Conflict, title: result.ErrorCode),
        WebsiteApiOutcome.Unavailable => Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: result.ErrorCode),
        _ => Problem(statusCode: StatusCodes.Status502BadGateway, title: result.ErrorCode ?? "ASQ-WEBSITE-API-UNEXPECTED"),
    };
}
