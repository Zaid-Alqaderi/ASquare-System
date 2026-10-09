using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Careers.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Careers.Api.Controllers;

[ApiController]
[Authorize(Policy = InternalAuthorizationPolicies.AuthenticatedInternalUser)]
[Route("api/v1/careers/opportunities")]
public sealed class InternalCareerOpportunitiesController(
    IExternalRequestIdentityAccessor identityAccessor,
    ICurrentEmployeeContextResolver employeeResolver,
    ICareerOpportunityManagementService management) : ControllerBase
{
    [HttpGet("capabilities")]
    [ProducesResponseType(typeof(CareerManagementCapabilitiesDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CareerManagementCapabilitiesDto>> GetCapabilitiesAsync(
        CancellationToken cancellationToken = default)
    {
        var caller = await ResolveCallerAsync(cancellationToken);
        return caller is null
            ? Unauthorized()
            : Ok(await management.GetCapabilitiesAsync(caller, cancellationToken));
    }

    [HttpPost]
    [ProducesResponseType(typeof(PublishedCareerOpportunityDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PublishedCareerOpportunityDto>> CreateAsync(
        [FromBody] CreatePublishedCareerOpportunityDocument document,
        CancellationToken cancellationToken = default)
    {
        var caller = await ResolveCallerAsync(cancellationToken);
        if (caller is null)
        {
            return Unauthorized();
        }

        if (!TryReadCorrelationId(out var correlationId))
        {
            return BadRequest(new { detail = "X-Correlation-Id must be a non-empty UUID." });
        }

        var result = await management.CreatePublishedAsync(
            caller,
            correlationId,
            document,
            cancellationToken);
        return result switch
        {
            CareerOpportunityCreateResult.Success success => Created(
                $"/api/v1/career-opportunities/{Uri.EscapeDataString(success.Opportunity.Slug)}",
                success.Opportunity),
            CareerOpportunityCreateResult.ValidationFailed failed => BadRequest(new { detail = failed.Detail }),
            CareerOpportunityCreateResult.DepartmentUnavailable => Conflict(new
            {
                detail = "The department does not have published public-site content, so this opportunity cannot be displayed publicly.",
            }),
            CareerOpportunityCreateResult.SlugConflict => Conflict(new
            {
                detail = "Another career opportunity already uses this slug.",
            }),
            CareerOpportunityCreateResult.Denied => StatusCode(StatusCodes.Status403Forbidden),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(CareerOpportunityManagementDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CareerOpportunityManagementDetailDto>> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var caller = await ResolveCallerAsync(cancellationToken);
        if (caller is null)
        {
            return Unauthorized();
        }

        var result = await management.GetByIdAsync(caller, id, cancellationToken);
        return result switch
        {
            CareerOpportunityGetResult.Success success => Ok(success.Opportunity),
            CareerOpportunityGetResult.NotFound => NotFound(),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(CareerOpportunityManagementDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CareerOpportunityManagementDetailDto>> UpdateAsync(
        Guid id,
        [FromBody] UpdatePublishedCareerOpportunityDocument document,
        CancellationToken cancellationToken = default)
    {
        var caller = await ResolveCallerAsync(cancellationToken);
        if (caller is null)
        {
            return Unauthorized();
        }

        var result = await management.UpdateAsync(caller, id, document, cancellationToken);
        return result switch
        {
            CareerOpportunityUpdateResult.Success success => Ok(success.Opportunity),
            CareerOpportunityUpdateResult.ValidationFailed failed => BadRequest(new { detail = failed.Detail }),
            CareerOpportunityUpdateResult.NotFound => NotFound(),
            CareerOpportunityUpdateResult.Denied => StatusCode(StatusCodes.Status403Forbidden),
            CareerOpportunityUpdateResult.SlugConflict => Conflict(new
            {
                detail = "Another career opportunity already uses this slug.",
            }),
            CareerOpportunityUpdateResult.ConcurrencyConflict => Conflict(new
            {
                detail = "This opportunity was changed elsewhere. Reload and try again.",
            }),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType(typeof(CareerOpportunityManagementDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CareerOpportunityManagementDetailDto>> ArchiveAsync(
        Guid id,
        [FromBody] ArchiveCareerOpportunityRequest request,
        CancellationToken cancellationToken = default)
    {
        var caller = await ResolveCallerAsync(cancellationToken);
        if (caller is null)
        {
            return Unauthorized();
        }

        var result = await management.ArchiveAsync(caller, id, request.RowVersion, cancellationToken);
        return result switch
        {
            CareerOpportunityLifecycleResult.Success success => Ok(success.Opportunity),
            CareerOpportunityLifecycleResult.NoOp noOp => Ok(noOp.Opportunity),
            CareerOpportunityLifecycleResult.NotFound => NotFound(),
            CareerOpportunityLifecycleResult.Denied => StatusCode(StatusCodes.Status403Forbidden),
            CareerOpportunityLifecycleResult.ConcurrencyConflict => Conflict(new
            {
                detail = "This opportunity was changed elsewhere. Reload and try again.",
            }),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    private async Task<CurrentEmployeeAuthorizationContext?> ResolveCallerAsync(CancellationToken cancellationToken)
    {
        var identity = await identityAccessor.ReadAsync(cancellationToken);
        return identity.IsAuthenticated
            ? await employeeResolver.ResolveAsync(identity, cancellationToken)
            : null;
    }

    private bool TryReadCorrelationId(out Guid correlationId)
    {
        correlationId = Guid.Empty;
        if (!Request.Headers.TryGetValue("X-Correlation-Id", out var values) || values.Count != 1)
        {
            return false;
        }

        return Guid.TryParse(values[0], out correlationId) && correlationId != Guid.Empty;
    }
}

public sealed record ArchiveCareerOpportunityRequest(Guid RowVersion);
