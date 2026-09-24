using A.Square.InternalSystem.Careers.Application.Opportunities.GetCareerOpportunityBySlug;
using A.Square.InternalSystem.Careers.Application.Opportunities.ListCareerOpportunities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Careers.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/career-opportunities")]
public sealed class CareerOpportunitiesController(
    IListCareerOpportunities listCareerOpportunities,
    IGetCareerOpportunityBySlug getCareerOpportunityBySlug) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> ListAsync(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        CancellationToken cancellationToken = default) =>
        Ok(await listCareerOpportunities.ExecuteAsync(page, pageSize, cancellationToken));

    [HttpGet("{slug}")]
    public async Task<IActionResult> GetBySlugAsync(string slug, CancellationToken cancellationToken)
    {
        var opportunity = await getCareerOpportunityBySlug.ExecuteAsync(slug, cancellationToken);
        return opportunity is null ? NotFound() : Ok(opportunity);
    }
}
