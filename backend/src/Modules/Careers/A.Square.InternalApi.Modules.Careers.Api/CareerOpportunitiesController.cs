using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Modules.Careers.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalApi.Modules.Careers.Api;

[ApiController]
[Route("api/internal/v1/career-opportunities")]
[Authorize(Policy = InternalCapabilities.CareerOpportunityManage)]
public sealed class CareerOpportunitiesController : ControllerBase
{
    private readonly ICareerOpportunityManagementService _service;
    private readonly ICurrentActorAccessor _actorAccessor;

    public CareerOpportunitiesController(
        ICareerOpportunityManagementService service,
        ICurrentActorAccessor actorAccessor)
    {
        _service = service;
        _actorAccessor = actorAccessor;
    }

    [HttpGet]
    [ProducesResponseType(typeof(InternalCareerOpportunityPageDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalCareerOpportunityPageDto>> ListAsync(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _service.ListAsync(page, pageSize, cancellationToken);
        if (result.Error != CareerOpportunityOperationError.None)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);
        }

        return Ok(result.Value);
    }

    [HttpGet("{id:guid}", Name = "GetInternalCareerOpportunity")]
    [ProducesResponseType(typeof(InternalCareerOpportunityDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InternalCareerOpportunityDetailDto>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var result = await _service.GetAsync(id, cancellationToken);
        if (result.Error == CareerOpportunityOperationError.NotFound)
        {
            return NotFound();
        }

        return Ok(result.Value);
    }

    [HttpPost]
    [ProducesResponseType(typeof(InternalCareerOpportunityDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InternalCareerOpportunityDetailDto>> CreateAsync(
        [FromBody] CreateCareerOpportunityCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.CreateAsync(command, actor, cancellationToken);

        if (result.Error != CareerOpportunityOperationError.None)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);
        }

        return CreatedAtRoute("GetInternalCareerOpportunity", new { id = result.Value!.Id }, result.Value);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(InternalCareerOpportunityDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InternalCareerOpportunityDetailDto>> UpdateAsync(
        Guid id,
        [FromBody] UpdateCareerOpportunityCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.UpdateAsync(id, command, actor, cancellationToken);

        if (result.Error == CareerOpportunityOperationError.NotFound) return NotFound();
        if (result.Error != CareerOpportunityOperationError.None)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("{id:guid}/open")]
    [ProducesResponseType(typeof(InternalCareerOpportunityDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalCareerOpportunityDetailDto>> OpenAsync(
        Guid id,
        [FromBody] OpenCareerOpportunityCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.OpenAsync(id, command, actor, cancellationToken);

        if (result.Error == CareerOpportunityOperationError.NotFound) return NotFound();
        if (result.Error != CareerOpportunityOperationError.None)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("{id:guid}/close")]
    [ProducesResponseType(typeof(InternalCareerOpportunityDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalCareerOpportunityDetailDto>> CloseAsync(
        Guid id,
        [FromBody] CloseCareerOpportunityCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.CloseAsync(id, command, actor, cancellationToken);

        if (result.Error == CareerOpportunityOperationError.NotFound) return NotFound();
        if (result.Error != CareerOpportunityOperationError.None)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType(typeof(InternalCareerOpportunityDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalCareerOpportunityDetailDto>> ArchiveAsync(
        Guid id,
        [FromBody] ArchiveCareerOpportunityCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.ArchiveAsync(id, command, actor, cancellationToken);

        if (result.Error == CareerOpportunityOperationError.NotFound) return NotFound();
        if (result.Error != CareerOpportunityOperationError.None)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);

        return Ok(result.Value);
    }

    private async Task<CareerOpportunityActorContext> GetActorContextAsync(CancellationToken cancellationToken)
    {
        var currentActor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        return new CareerOpportunityActorContext(
            currentActor?.ObjectId.ToString() ?? "system",
            currentActor?.DisplayNameSnapshot ?? "System",
            HttpContext.TraceIdentifier);
    }
}
