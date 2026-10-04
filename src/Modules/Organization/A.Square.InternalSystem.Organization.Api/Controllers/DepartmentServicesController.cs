using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Application.ServiceManagement;
using A.Square.InternalSystem.Website.Submissions.Application.ServiceManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Organization.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/internal/v1/departments")]
public sealed class DepartmentServicesController(
    IServiceManagementQueries queries,
    IServiceManagementCommands commands,
    ICurrentEmployeeAccessor employeeAccessor) : ControllerBase
{
    [HttpGet("{departmentId:guid}/services")]
    [ProducesResponseType(typeof(IReadOnlyList<InternalServiceListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<InternalServiceListItemDto>>> ListByDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        var employee = await employeeAccessor.GetAsync(cancellationToken);
        if (employee is null || !ServiceManagementAccess.CanManageDepartment(employee, departmentId))
        {
            return Forbid();
        }

        var result = await queries.ListByDepartmentAsync(departmentId, ToActor(employee), cancellationToken);
        return FromResult(result);
    }

    [HttpPost("{departmentId:guid}/services")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<InternalServiceDetailDto>> CreateRootAsync(
        Guid departmentId,
        [FromBody] CreateServiceRootCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.DepartmentId != departmentId)
        {
            return BadRequest();
        }

        var employee = await employeeAccessor.GetAsync(cancellationToken);
        if (employee is null || !ServiceManagementAccess.CanManageDepartment(employee, departmentId))
        {
            return Forbid();
        }

        var result = await commands.CreateRootAsync(command, ToActor(employee), cancellationToken);
        if (result.Error != ServiceOperationError.None)
        {
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
        }

        return CreatedAtRoute("GetInternalService", new { id = result.Value!.Id }, result.Value);
    }

    [HttpGet("services/{id:guid}", Name = "GetInternalService")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InternalServiceDetailDto>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var access = await RequireManageServiceAsync(id, cancellationToken);
        if (access.Failure is not null)
        {
            return access.Failure;
        }

        var result = await queries.GetAsync(id, ToActor(access.Employee!), cancellationToken);
        return result.Error == ServiceOperationError.NotFound
            ? NotFound()
            : FromResult(result);
    }

    [HttpPut("services/{id:guid}/draft")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceDetailDto>> SaveDraftAsync(
        Guid id,
        [FromBody] SaveServiceDraftCommand command,
        CancellationToken cancellationToken = default)
    {
        var access = await RequireManageServiceAsync(id, cancellationToken);
        if (access.Failure is not null)
        {
            return access.Failure;
        }

        return FromResult(await commands.SaveDraftAsync(id, command, ToActor(access.Employee!), cancellationToken));
    }

    [HttpPost("services/{id:guid}/publish")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceDetailDto>> PublishAsync(
        Guid id,
        [FromBody] PublishServiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var access = await RequireManageServiceAsync(id, cancellationToken);
        if (access.Failure is not null)
        {
            return access.Failure;
        }

        return FromResult(await commands.PublishAsync(id, command, ToActor(access.Employee!), cancellationToken));
    }

    [HttpPost("services/{id:guid}/unpublish")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceDetailDto>> UnpublishAsync(
        Guid id,
        [FromBody] UnpublishServiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var access = await RequireManageServiceAsync(id, cancellationToken);
        if (access.Failure is not null)
        {
            return access.Failure;
        }

        return FromResult(await commands.UnpublishAsync(id, command, ToActor(access.Employee!), cancellationToken));
    }

    [HttpPost("services/{id:guid}/archive")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceDetailDto>> ArchiveAsync(
        Guid id,
        [FromBody] ArchiveServiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var access = await RequireManageServiceAsync(id, cancellationToken);
        if (access.Failure is not null)
        {
            return access.Failure;
        }

        return FromResult(await commands.ArchiveAsync(id, command, ToActor(access.Employee!), cancellationToken));
    }

    [HttpPost("services/{id:guid}/restore")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceDetailDto>> RestoreDraftAsync(
        Guid id,
        [FromBody] RestoreServiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var access = await RequireManageServiceAsync(id, cancellationToken);
        if (access.Failure is not null)
        {
            return access.Failure;
        }

        return FromResult(await commands.RestoreDraftAsync(id, command, ToActor(access.Employee!), cancellationToken));
    }

    [HttpGet("{departmentId:guid}/service-catalog")]
    [ProducesResponseType(typeof(InternalServiceCatalogDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InternalServiceCatalogDto>> GetCatalogAsync(
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        var employee = await employeeAccessor.GetAsync(cancellationToken);
        if (employee is null || !ServiceManagementAccess.CanManageDepartment(employee, departmentId))
        {
            return Forbid();
        }

        var result = await queries.GetCatalogAsync(departmentId, ToActor(employee), cancellationToken);
        return result.Error == ServiceOperationError.NotFound
            ? NotFound()
            : FromResult(result);
    }

    [HttpPut("{departmentId:guid}/service-catalog/draft")]
    [ProducesResponseType(typeof(InternalServiceCatalogDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceCatalogDto>> SaveCatalogDraftAsync(
        Guid departmentId,
        [FromBody] SaveServiceCatalogDraftCommand command,
        CancellationToken cancellationToken = default)
    {
        var employee = await employeeAccessor.GetAsync(cancellationToken);
        if (employee is null || !ServiceManagementAccess.CanManageDepartment(employee, departmentId))
        {
            return Forbid();
        }

        return FromResult(await commands.SaveCatalogDraftAsync(departmentId, command, ToActor(employee), cancellationToken));
    }

    [HttpPost("{departmentId:guid}/service-catalog/publish")]
    [ProducesResponseType(typeof(InternalServiceCatalogDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InternalServiceCatalogDto>> PublishCatalogAsync(
        Guid departmentId,
        [FromBody] PublishServiceCatalogCommand command,
        CancellationToken cancellationToken = default)
    {
        var employee = await employeeAccessor.GetAsync(cancellationToken);
        if (employee is null || !ServiceManagementAccess.CanManageDepartment(employee, departmentId))
        {
            return Forbid();
        }

        return FromResult(await commands.PublishCatalogAsync(departmentId, command, ToActor(employee), cancellationToken));
    }

    private async Task<(CurrentEmployeeAuthorizationContext? Employee, ActionResult? Failure)> RequireManageServiceAsync(
        Guid serviceId,
        CancellationToken cancellationToken)
    {
        var employee = await employeeAccessor.GetAsync(cancellationToken);
        if (employee is null)
        {
            return (null, NotFound());
        }

        var existing = await queries.GetAsync(serviceId, ToActor(employee), cancellationToken);
        if (existing.Error != ServiceOperationError.None || existing.Value is null)
        {
            return (null, NotFound());
        }

        if (!ServiceManagementAccess.CanManageDepartment(employee, existing.Value.DepartmentId))
        {
            return (null, NotFound());
        }

        return (employee, null);
    }

    private ServiceActor ToActor(CurrentEmployeeAuthorizationContext employee) =>
        new(employee.EmployeeId, CorrelationId());

    private Guid CorrelationId() =>
        Guid.TryParse(Request.Headers["X-Correlation-ID"].FirstOrDefault(), out var correlationId)
        && correlationId != Guid.Empty
            ? correlationId
            : Guid.NewGuid();

    private ActionResult<T> FromResult<T>(ServiceOperationResult<T> result)
    {
        if (result.Error == ServiceOperationError.None)
        {
            return Ok(result.Value);
        }

        if (result.Error == ServiceOperationError.NotFound)
        {
            return NotFound();
        }

        return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
    }

    private static int StatusFor(ServiceOperationError error) => error switch
    {
        ServiceOperationError.NotFound => StatusCodes.Status404NotFound,
        ServiceOperationError.Conflict => StatusCodes.Status409Conflict,
        ServiceOperationError.Forbidden => StatusCodes.Status403Forbidden,
        ServiceOperationError.DependencyUnavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest,
    };
}
