using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Application.ServiceManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Organization.Api.Controllers;

/// <summary>
/// Internal management of the services a department offers on the public site.
/// Allowed for the CEO and for the Head of the owning department.
/// </summary>
[ApiController]
[Authorize]
[Route("api/internal/v1/departments")]
public sealed class DepartmentServicesController(
    IServiceManagementService services,
    ICurrentEmployeeAccessor currentEmployee) : ControllerBase
{
    [HttpGet("{departmentId:guid}/services")]
    [ProducesResponseType(typeof(IReadOnlyList<InternalServiceListItemDto>), StatusCodes.Status200OK)]
    public Task<ActionResult<IReadOnlyList<InternalServiceListItemDto>>> ListAsync(
        Guid departmentId,
        CancellationToken cancellationToken) =>
        RunForDepartmentAsync(
            departmentId,
            (_, ct) => services.ListByDepartmentAsync(departmentId, ct),
            cancellationToken);

    [HttpGet("services/{id:guid}", Name = "GetInternalService")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ActionResult<InternalServiceDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        RunForServiceAsync(id, (_, ct) => services.GetAsync(id, ct), cancellationToken);

    [HttpPost("{departmentId:guid}/services")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InternalServiceDetailDto>> CreateRootAsync(
        Guid departmentId,
        [FromBody] CreateServiceRootCommand command,
        CancellationToken cancellationToken)
    {
        if (command.DepartmentId != departmentId)
        {
            return BadRequest();
        }

        var result = await RunForDepartmentAsync(
            departmentId,
            (actor, ct) => services.CreateRootAsync(command, actor, ct),
            cancellationToken);
        return result.Result is OkObjectResult { Value: InternalServiceDetailDto created }
            ? CreatedAtRoute("GetInternalService", new { id = created.Id }, created)
            : result;
    }

    [HttpPut("services/{id:guid}/draft")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public Task<ActionResult<InternalServiceDetailDto>> SaveDraftAsync(
        Guid id,
        [FromBody] SaveServiceDraftCommand command,
        CancellationToken cancellationToken) =>
        RunForServiceAsync(id, (actor, ct) => services.SaveDraftAsync(id, command, actor, ct), cancellationToken);

    [HttpPost("services/{id:guid}/publish")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public Task<ActionResult<InternalServiceDetailDto>> PublishAsync(
        Guid id,
        [FromBody] PublishServiceCommand command,
        CancellationToken cancellationToken) =>
        RunForServiceAsync(id, (actor, ct) => services.PublishAsync(id, command, actor, ct), cancellationToken);

    [HttpPost("services/{id:guid}/unpublish")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public Task<ActionResult<InternalServiceDetailDto>> UnpublishAsync(
        Guid id,
        [FromBody] UnpublishServiceCommand command,
        CancellationToken cancellationToken) =>
        RunForServiceAsync(id, (actor, ct) => services.UnpublishAsync(id, command, actor, ct), cancellationToken);

    [HttpPost("services/{id:guid}/archive")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public Task<ActionResult<InternalServiceDetailDto>> ArchiveAsync(
        Guid id,
        [FromBody] ArchiveServiceCommand command,
        CancellationToken cancellationToken) =>
        RunForServiceAsync(id, (actor, ct) => services.ArchiveAsync(id, command, actor, ct), cancellationToken);

    [HttpPost("services/{id:guid}/restore")]
    [ProducesResponseType(typeof(InternalServiceDetailDto), StatusCodes.Status200OK)]
    public Task<ActionResult<InternalServiceDetailDto>> RestoreDraftAsync(
        Guid id,
        [FromBody] RestoreServiceCommand command,
        CancellationToken cancellationToken) =>
        RunForServiceAsync(id, (actor, ct) => services.RestoreDraftAsync(id, command, actor, ct), cancellationToken);

    [HttpGet("{departmentId:guid}/service-catalog")]
    [ProducesResponseType(typeof(InternalServiceCatalogDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ActionResult<InternalServiceCatalogDto>> GetCatalogAsync(
        Guid departmentId,
        CancellationToken cancellationToken) =>
        RunForDepartmentAsync(departmentId, (_, ct) => services.GetCatalogAsync(departmentId, ct), cancellationToken);

    [HttpPut("{departmentId:guid}/service-catalog/draft")]
    [ProducesResponseType(typeof(InternalServiceCatalogDto), StatusCodes.Status200OK)]
    public Task<ActionResult<InternalServiceCatalogDto>> SaveCatalogDraftAsync(
        Guid departmentId,
        [FromBody] SaveServiceCatalogDraftCommand command,
        CancellationToken cancellationToken) =>
        RunForDepartmentAsync(
            departmentId,
            (actor, ct) => services.SaveCatalogDraftAsync(departmentId, command, actor, ct),
            cancellationToken);

    [HttpPost("{departmentId:guid}/service-catalog/publish")]
    [ProducesResponseType(typeof(InternalServiceCatalogDto), StatusCodes.Status200OK)]
    public Task<ActionResult<InternalServiceCatalogDto>> PublishCatalogAsync(
        Guid departmentId,
        [FromBody] PublishServiceCatalogCommand command,
        CancellationToken cancellationToken) =>
        RunForDepartmentAsync(
            departmentId,
            (actor, ct) => services.PublishCatalogAsync(departmentId, command, actor, ct),
            cancellationToken);

    /// <summary>Runs an operation once the caller is allowed to manage <paramref name="departmentId"/>.</summary>
    private async Task<ActionResult<T>> RunForDepartmentAsync<T>(
        Guid departmentId,
        Func<ServiceActor, CancellationToken, Task<ServiceOperationResult<T>>> operation,
        CancellationToken cancellationToken)
    {
        var employee = await currentEmployee.GetAsync(cancellationToken);
        if (employee is null || !ServiceManagementAccess.CanManageDepartment(employee, departmentId))
        {
            return Forbid();
        }

        return ToActionResult(await operation(ToActor(employee), cancellationToken));
    }

    /// <summary>
    /// Runs an operation on an existing service. Missing services and services of departments the
    /// caller cannot manage are both reported as 404 so service ids cannot be probed.
    /// </summary>
    private async Task<ActionResult<T>> RunForServiceAsync<T>(
        Guid serviceId,
        Func<ServiceActor, CancellationToken, Task<ServiceOperationResult<T>>> operation,
        CancellationToken cancellationToken)
    {
        var employee = await currentEmployee.GetAsync(cancellationToken);
        if (employee is null || !ServiceManagementAccess.CanManageAnyDepartment(employee))
        {
            return NotFound();
        }

        var department = await services.GetServiceDepartmentAsync(serviceId, cancellationToken);
        if (department.Error != ServiceOperationError.None
            || !ServiceManagementAccess.CanManageDepartment(employee, department.Value))
        {
            return NotFound();
        }

        return ToActionResult(await operation(ToActor(employee), cancellationToken));
    }

    private ServiceActor ToActor(CurrentEmployeeAuthorizationContext employee) =>
        new(employee.EmployeeId, CorrelationId());

    private Guid CorrelationId() =>
        Guid.TryParse(Request.Headers["X-Correlation-ID"].FirstOrDefault(), out var correlationId)
            && correlationId != Guid.Empty
            ? correlationId
            : Guid.NewGuid();

    private ActionResult<T> ToActionResult<T>(ServiceOperationResult<T> result) =>
        result.Error switch
        {
            ServiceOperationError.None => Ok(result.Value),
            ServiceOperationError.NotFound => NotFound(),
            ServiceOperationError.Conflict => Problem(statusCode: StatusCodes.Status409Conflict, title: result.ErrorCode),
            ServiceOperationError.Forbidden => Forbid(),
            _ => Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorCode),
        };
}
