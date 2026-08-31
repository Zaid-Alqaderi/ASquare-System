using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Modules.Departments.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalApi.Modules.Departments.Api;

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
        var result = await _service.ListByDepartmentAsync(departmentId, cancellationToken);
        if (result.Error != ServiceOperationError.None)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);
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
        var result = await _service.GetAsync(id, cancellationToken);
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

        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.CreateRootAsync(command, actor, cancellationToken);

        if (result.Error != ServiceOperationError.None)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);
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
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.SaveDraftAsync(id, command, actor, cancellationToken);

        if (result.Error == ServiceOperationError.NotFound) return NotFound();
        if (result.Error != ServiceOperationError.None)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("services/{id:guid}/publish")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceDetailDto>> PublishAsync(
        Guid id,
        [FromBody] PublishServiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.PublishAsync(id, command, actor, cancellationToken);

        if (result.Error == ServiceOperationError.NotFound) return NotFound();
        if (result.Error != ServiceOperationError.None)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("services/{id:guid}/unpublish")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceDetailDto>> UnpublishAsync(
        Guid id,
        [FromBody] UnpublishServiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.UnpublishAsync(id, command, actor, cancellationToken);

        if (result.Error == ServiceOperationError.NotFound) return NotFound();
        if (result.Error != ServiceOperationError.None)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("services/{id:guid}/archive")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceDetailDto>> ArchiveAsync(
        Guid id,
        [FromBody] ArchiveServiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.ArchiveAsync(id, command, actor, cancellationToken);

        if (result.Error == ServiceOperationError.NotFound) return NotFound();
        if (result.Error != ServiceOperationError.None)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("services/{id:guid}/restore")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceDetailDto>> RestoreDraftAsync(
        Guid id,
        [FromBody] RestoreServiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.RestoreDraftAsync(id, command, actor, cancellationToken);

        if (result.Error == ServiceOperationError.NotFound) return NotFound();
        if (result.Error != ServiceOperationError.None)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpGet("{departmentId:guid}/service-catalog")]
    [ProducesResponseType(typeof(InternalServiceCatalogDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InternalServiceCatalogDto>> GetCatalogAsync(
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        var result = await _service.GetCatalogAsync(departmentId, cancellationToken);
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
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.SaveCatalogDraftAsync(departmentId, command, actor, cancellationToken);

        if (result.Error == ServiceOperationError.NotFound) return NotFound();
        if (result.Error != ServiceOperationError.None)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);

        return Ok(result.Value);
    }

    [HttpPost("{departmentId:guid}/service-catalog/publish")]
    [ProducesResponseType(typeof(InternalServiceCatalogDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceCatalogDto>> PublishCatalogAsync(
        Guid departmentId,
        [FromBody] PublishServiceCatalogCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await GetActorContextAsync(cancellationToken);
        var result = await _service.PublishCatalogAsync(departmentId, command, actor, cancellationToken);

        if (result.Error == ServiceOperationError.NotFound) return NotFound();
        if (result.Error != ServiceOperationError.None)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode);

        return Ok(result.Value);
    }

    private async Task<ServiceActorContext> GetActorContextAsync(CancellationToken cancellationToken)
    {
        var currentActor = await _actorAccessor.GetCurrentAsync(cancellationToken);
        return new ServiceActorContext(
            currentActor?.TenantId ?? Guid.Empty,
            currentActor?.ObjectId ?? Guid.Empty,
            Guid.TryParse(HttpContext.TraceIdentifier, out var correlationId) ? correlationId : Guid.Empty);
    }
}
