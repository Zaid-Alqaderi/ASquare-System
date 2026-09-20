using A.Square.InternalSystem.Authorization;
using A.Square.InternalSystem.Departments.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Departments.Api;

[ApiController]
[Route("api/internal/v1/departments")]
[Authorize(Policy = InternalCapabilities.ServiceManage)]
public sealed class ServicesController : ControllerBase
{
    private readonly IServiceManagementService _service;
    private readonly ICurrentActorAccessor _actorAccessor;

    public ServicesController(
        IServiceManagementService service,
        ICurrentActorAccessor actorAccessor)
    {
        _service = service;
        _actorAccessor = actorAccessor;
    }

    [HttpGet("{departmentId:guid}/services")]
    [ProducesResponseType(typeof(IReadOnlyList<InternalServiceListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<InternalServiceListItemDto>>> ListByDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        if (!await CanManageDepartmentAsync(departmentId, cancellationToken)) return Forbid();
        var actor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        if (actor is null) return Forbid();
        var result = await _service.ListByDepartmentAsync(departmentId, ToActorContext(actor), cancellationToken);
        if (result.Error != ServiceOperationError.None)
        {
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
        }

        return Ok(result.Value);
    }

    [HttpGet("services/{id:guid}", Name = "GetInternalService")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InternalServiceDetailDto>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var actor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        if (actor is null) return NotFound();
        var access = await CanManageServiceAsync(id, actor, cancellationToken);
        if (!access.Allowed) return ManageFailure(access.Error);
        var result = await _service.GetAsync(id, ToActorContext(actor), cancellationToken);
        if (result.Error == ServiceOperationError.NotFound)
        {
            return NotFound();
        }

        return Ok(result.Value);
    }

    [HttpPost("{departmentId:guid}/services")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InternalServiceDetailDto>> CreateRootAsync(
        Guid departmentId,
        [FromBody] CreateServiceRootCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.DepartmentId != departmentId)
        {
            return BadRequest();
        }

        if (!await CanManageDepartmentAsync(departmentId, cancellationToken)) return Forbid();

        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.CreateRootAsync(command, actor, cancellationToken);

        if (result.Error != ServiceOperationError.None)
        {
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
        }

        return CreatedAtRoute("GetInternalService", new { id = result.Value!.Id }, result.Value);
    }

    [HttpPut("services/{id:guid}/draft")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InternalServiceDetailDto>> SaveDraftAsync(
        Guid id,
        [FromBody] SaveServiceDraftCommand command,
        CancellationToken cancellationToken = default)
    {
        var access = await CanManageServiceAsync(id, cancellationToken);
        if (!access.Allowed) return ManageFailure(access.Error);
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.SaveDraftAsync(id, command, actor, cancellationToken);

        if (result.Error == ServiceOperationError.NotFound) return NotFound();
        if (result.Error != ServiceOperationError.None)
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("services/{id:guid}/publish")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceDetailDto>> PublishAsync(
        Guid id,
        [FromBody] PublishServiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var access = await CanManageServiceAsync(id, cancellationToken);
        if (!access.Allowed) return ManageFailure(access.Error);
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.PublishAsync(id, command, actor, cancellationToken);

        if (result.Error == ServiceOperationError.NotFound) return NotFound();
        if (result.Error != ServiceOperationError.None)
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("services/{id:guid}/unpublish")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceDetailDto>> UnpublishAsync(
        Guid id,
        [FromBody] UnpublishServiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var access = await CanManageServiceAsync(id, cancellationToken);
        if (!access.Allowed) return ManageFailure(access.Error);
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.UnpublishAsync(id, command, actor, cancellationToken);

        if (result.Error == ServiceOperationError.NotFound) return NotFound();
        if (result.Error != ServiceOperationError.None)
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("services/{id:guid}/archive")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceDetailDto>> ArchiveAsync(
        Guid id,
        [FromBody] ArchiveServiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var access = await CanManageServiceAsync(id, cancellationToken);
        if (!access.Allowed) return ManageFailure(access.Error);
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.ArchiveAsync(id, command, actor, cancellationToken);

        if (result.Error == ServiceOperationError.NotFound) return NotFound();
        if (result.Error != ServiceOperationError.None)
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("services/{id:guid}/restore")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceDetailDto>> RestoreDraftAsync(
        Guid id,
        [FromBody] RestoreServiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var access = await CanManageServiceAsync(id, cancellationToken);
        if (!access.Allowed) return ManageFailure(access.Error);
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.RestoreDraftAsync(id, command, actor, cancellationToken);

        if (result.Error == ServiceOperationError.NotFound) return NotFound();
        if (result.Error != ServiceOperationError.None)
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpGet("{departmentId:guid}/service-catalog")]
    [ProducesResponseType(typeof(InternalServiceCatalogDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InternalServiceCatalogDto>> GetCatalogAsync(
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        if (!await CanManageDepartmentAsync(departmentId, cancellationToken)) return Forbid();
        var actor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        if (actor is null) return Forbid();
        var result = await _service.GetCatalogAsync(departmentId, ToActorContext(actor), cancellationToken);
        if (result.Error == ServiceOperationError.NotFound)
        {
            return NotFound();
        }

        return Ok(result.Value);
    }

    [HttpPut("{departmentId:guid}/service-catalog/draft")]
    [ProducesResponseType(typeof(InternalServiceCatalogDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InternalServiceCatalogDto>> SaveCatalogDraftAsync(
        Guid departmentId,
        [FromBody] SaveServiceCatalogDraftCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanManageDepartmentAsync(departmentId, cancellationToken)) return Forbid();
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.SaveCatalogDraftAsync(departmentId, command, actor, cancellationToken);

        if (result.Error == ServiceOperationError.NotFound) return NotFound();
        if (result.Error != ServiceOperationError.None)
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("{departmentId:guid}/service-catalog/publish")]
    [ProducesResponseType(typeof(InternalServiceCatalogDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceCatalogDto>> PublishCatalogAsync(
        Guid departmentId,
        [FromBody] PublishServiceCatalogCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanManageDepartmentAsync(departmentId, cancellationToken)) return Forbid();
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.PublishCatalogAsync(departmentId, command, actor, cancellationToken);

        if (result.Error == ServiceOperationError.NotFound) return NotFound();
        if (result.Error != ServiceOperationError.None)
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);

        return Ok(result.Value);
    }

    private async Task<ServiceActorContext> GetActorContextAsync(CancellationToken cancellationToken)
    {
        var currentActor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        return new ServiceActorContext(
            currentActor?.TenantId ?? Guid.Empty,
            currentActor?.ObjectId ?? Guid.Empty,
            CorrelationId(),
            currentActor?.BusinessRole.ToString(),
            currentActor?.DepartmentIds);
    }

    private async Task<bool> CanManageDepartmentAsync(Guid departmentId, CancellationToken cancellationToken)
    {
        var actor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        return actor is not null
            && (actor.BusinessRole == BusinessRole.ChiefExecutiveOfficer
                || (actor.BusinessRole == BusinessRole.Head
                    && actor.DepartmentIds.Contains(departmentId)));
    }

    private async Task<(bool Allowed, ServiceOperationError Error)> CanManageServiceAsync(Guid serviceId, CancellationToken cancellationToken)
    {
        var actor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        if (actor is null) return (false, ServiceOperationError.NotFound);
        return await CanManageServiceAsync(serviceId, actor, cancellationToken);
    }

    private async Task<(bool Allowed, ServiceOperationError Error)> CanManageServiceAsync(Guid serviceId, InternalActor actor, CancellationToken cancellationToken)
    {
        if (actor.BusinessRole == BusinessRole.ChiefExecutiveOfficer) return (true, ServiceOperationError.None);
        if (actor.BusinessRole != BusinessRole.Head) return (false, ServiceOperationError.NotFound);

        var existing = await _service.GetAsync(serviceId, ToActorContext(actor), cancellationToken);
        if (existing.Error != ServiceOperationError.None)
        {
            return (false, existing.Error);
        }

        return existing.Value is not null && actor.DepartmentIds.Contains(existing.Value.DepartmentId)
            ? (true, ServiceOperationError.None)
            : (false, ServiceOperationError.NotFound);
    }

    private ActionResult ManageFailure(ServiceOperationError error) =>
        error == ServiceOperationError.NotFound
            ? NotFound()
            : Problem(statusCode: StatusFor(error), title: error.ToString());

    private ServiceActorContext ToActorContext(InternalActor actor) =>
        new(
            actor.TenantId,
            actor.ObjectId,
            CorrelationId(),
            actor.BusinessRole.ToString(),
            actor.DepartmentIds);

    private Guid CorrelationId() =>
        Guid.TryParse(Request.Headers["X-Correlation-ID"].FirstOrDefault(), out var correlationId)
            && correlationId != Guid.Empty
            ? correlationId
            : Guid.NewGuid();

    private static int StatusFor(ServiceOperationError error) => error switch
    {
        ServiceOperationError.NotFound => StatusCodes.Status404NotFound,
        ServiceOperationError.Conflict => StatusCodes.Status409Conflict,
        ServiceOperationError.Forbidden => StatusCodes.Status403Forbidden,
        ServiceOperationError.DependencyUnavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest,
    };
}
