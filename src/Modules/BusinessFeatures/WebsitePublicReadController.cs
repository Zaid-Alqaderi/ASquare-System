using A.Square.InternalSystem.Authorization;
using A.Square.InternalSystem.WebsiteIntegration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.BusinessFeatures;

[ApiController]
[Route("api/internal/v1/website")]
public sealed class WebsitePublicReadController(IWebsitePublicReadClient website) : ControllerBase
{
    [HttpGet("site")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public Task<IActionResult> Site(CancellationToken cancellationToken) => Get(website.GetSiteAsync(cancellationToken));

    [HttpGet("departments")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public Task<IActionResult> Departments(CancellationToken cancellationToken) => Get(website.GetDepartmentsAsync(cancellationToken));

    [HttpGet("departments/{slug}")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public Task<IActionResult> Department(string slug, CancellationToken cancellationToken) => Get(website.GetDepartmentAsync(slug, cancellationToken));

    [HttpGet("services")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public Task<IActionResult> Services([FromQuery] string? department, CancellationToken cancellationToken) => Get(website.GetServicesAsync(department, cancellationToken));

    [HttpGet("career-opportunities")]
    [Authorize(Policy = InternalCapabilities.CareerOpportunityManage)]
    public Task<IActionResult> CareerOpportunities([FromQuery] int page = 1, [FromQuery] int pageSize = 12, [FromQuery] string? department = null, [FromQuery] string? engagementType = null, CancellationToken cancellationToken = default) => Get(website.GetCareerOpportunitiesAsync(page, pageSize, department, engagementType, cancellationToken));

    [HttpGet("career-opportunities/{slug}")]
    [Authorize(Policy = InternalCapabilities.CareerOpportunityManage)]
    public Task<IActionResult> CareerOpportunity(string slug, CancellationToken cancellationToken) => Get(website.GetCareerOpportunityAsync(slug, cancellationToken));

    [HttpGet("submission-settings")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public Task<IActionResult> SubmissionSettings(CancellationToken cancellationToken) => Get(website.GetSubmissionSettingsAsync(cancellationToken));

    private async Task<IActionResult> Get<T>(Task<WebsiteApiResponse<T>> task)
    {
        var result = await task;
        return result.Outcome switch
        {
            WebsiteApiOutcome.Success when result.Value is not null => Ok(result.Value),
            WebsiteApiOutcome.NotFound => Problem(statusCode: 404, title: result.ErrorCode),
            WebsiteApiOutcome.Validation => Problem(statusCode: 400, title: result.ErrorCode),
            WebsiteApiOutcome.Conflict => Problem(statusCode: 409, title: result.ErrorCode),
            WebsiteApiOutcome.Unavailable => Problem(statusCode: 503, title: result.ErrorCode),
            _ => Problem(statusCode: 502, title: result.ErrorCode ?? "ASQ-WEBSITE-API-UNEXPECTED"),
        };
    }
}
