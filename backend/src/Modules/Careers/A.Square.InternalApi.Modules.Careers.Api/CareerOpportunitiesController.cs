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
        [FromQuery] Guid? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        var actor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        if (!CanManageDepartment(actor, departmentId))
        {
            return Forbid();
        }

        var result = await _service.ListAsync(page, pageSize, departmentId, ToActorContext(actor!), cancellationToken);
        if (result.Error != CareerOpportunityOperationError.None)
        {
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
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
        var currentActor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        if (currentActor is null || !await CanManageOpportunityAsync(id, currentActor, cancellationToken)) return NotFound();
        var result = await _service.GetAsync(id, ToActorContext(currentActor), cancellationToken);
        if (result.Error == CareerOpportunityOperationError.NotFound)
        {
            return NotFound();
        }

        return Ok(result.Value);
    }

    [HttpGet("{id:guid}/history")]
    [ProducesResponseType(typeof(IReadOnlyList<InternalCareerOpportunityAuditDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<InternalCareerOpportunityAuditDto>>> HistoryAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var currentActor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        if (currentActor is null || !await CanManageOpportunityAsync(id, currentActor, cancellationToken)) return NotFound();
        var result = await _service.HistoryAsync(id, ToActorContext(currentActor), cancellationToken);
        if (result.Error == CareerOpportunityOperationError.NotFound) return NotFound();
        if (result.Error != CareerOpportunityOperationError.None)
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
        return Ok(result.Value);
    }

    [HttpPost]
    [ProducesResponseType(typeof(InternalCareerOpportunityDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InternalCareerOpportunityDetailDto>> CreateAsync(
        [FromBody] CreateCareerOpportunityCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        if (!CanManageDepartment(actor, command.DepartmentId)) return Forbid();
        var actorContext = await GetActorContextAsync(cancellationToken);
        var result = await _service.CreateAsync(command, actorContext, cancellationToken);

        if (result.Error != CareerOpportunityOperationError.None)
        {
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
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
        var currentActor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        if (currentActor is null || !await CanManageOpportunityAsync(id, currentActor, cancellationToken)) return NotFound();
        if (!CanManageDepartment(currentActor, command.DepartmentId)) return Forbid();
        var actorContext = await GetActorContextAsync(cancellationToken);
        var result = await _service.UpdateAsync(id, command, actorContext, cancellationToken);

        if (result.Error == CareerOpportunityOperationError.NotFound) return NotFound();
        if (result.Error != CareerOpportunityOperationError.None)
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("{id:guid}/open")]
    [ProducesResponseType(typeof(InternalCareerOpportunityDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalCareerOpportunityDetailDto>> OpenAsync(
        Guid id,
        [FromBody] OpenCareerOpportunityCommand command,
        CancellationToken cancellationToken = default)
    {
        var currentActor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        if (currentActor is null || !await CanManageOpportunityAsync(id, currentActor, cancellationToken)) return NotFound();
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.OpenAsync(id, command, actor, cancellationToken);

        if (result.Error == CareerOpportunityOperationError.NotFound) return NotFound();
        if (result.Error != CareerOpportunityOperationError.None)
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("{id:guid}/close")]
    [ProducesResponseType(typeof(InternalCareerOpportunityDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalCareerOpportunityDetailDto>> CloseAsync(
        Guid id,
        [FromBody] CloseCareerOpportunityCommand command,
        CancellationToken cancellationToken = default)
    {
        var currentActor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        if (currentActor is null || !await CanManageOpportunityAsync(id, currentActor, cancellationToken)) return NotFound();
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.CloseAsync(id, command, actor, cancellationToken);

        if (result.Error == CareerOpportunityOperationError.NotFound) return NotFound();
        if (result.Error != CareerOpportunityOperationError.None)
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType(typeof(InternalCareerOpportunityDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalCareerOpportunityDetailDto>> ArchiveAsync(
        Guid id,
        [FromBody] ArchiveCareerOpportunityCommand command,
        CancellationToken cancellationToken = default)
    {
        var currentActor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        if (currentActor is null || !await CanManageOpportunityAsync(id, currentActor, cancellationToken)) return NotFound();
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.ArchiveAsync(id, command, actor, cancellationToken);

        if (result.Error == CareerOpportunityOperationError.NotFound) return NotFound();
        if (result.Error != CareerOpportunityOperationError.None)
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);

        return Ok(result.Value);
    }

    private async Task<CareerOpportunityActorContext> GetActorContextAsync(CancellationToken cancellationToken)
    {
        var currentActor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        return new CareerOpportunityActorContext(
            currentActor?.TenantId ?? Guid.Empty,
            currentActor?.ObjectId ?? Guid.Empty,
            currentActor?.DisplayNameSnapshot ?? "System",
            CorrelationId(),
            currentActor?.BusinessRole.ToString(),
            currentActor?.DepartmentIds);
    }

    private async Task<bool> CanManageOpportunityAsync(Guid id, InternalActor actor, CancellationToken cancellationToken)
    {
        if (actor.BusinessRole == BusinessRole.ChiefExecutiveOfficer)
        {
            return true;
        }

        var existing = await _service.GetAsync(id, ToActorContext(actor), cancellationToken);
        return existing.Error == CareerOpportunityOperationError.None
            && existing.Value is not null
            && actor.DepartmentIds.Contains(existing.Value.DepartmentId);
    }

    private CareerOpportunityActorContext ToActorContext(InternalActor actor) =>
        new(
            actor.TenantId,
            actor.ObjectId,
            actor.DisplayNameSnapshot ?? "Internal user",
            CorrelationId(),
            actor.BusinessRole.ToString(),
            actor.DepartmentIds);

    private static bool CanManageDepartment(InternalActor? actor, Guid? departmentId) =>
        actor is not null
        && (actor.BusinessRole == BusinessRole.ChiefExecutiveOfficer
            || (actor.BusinessRole == BusinessRole.Head
                && departmentId is not null
                && actor.DepartmentIds.Contains(departmentId.Value)));

    private string CorrelationId() =>
        Guid.TryParse(Request.Headers["X-Correlation-ID"].FirstOrDefault(), out var correlationId)
            && correlationId != Guid.Empty
            ? correlationId.ToString("D")
            : Guid.NewGuid().ToString("D");

    private static int StatusFor(CareerOpportunityOperationError error) => error switch
    {
        CareerOpportunityOperationError.NotFound => StatusCodes.Status404NotFound,
        CareerOpportunityOperationError.Conflict => StatusCodes.Status409Conflict,
        CareerOpportunityOperationError.DependencyUnavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest,
    };
}
