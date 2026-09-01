using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Tasks.Application;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Modules.Tasks.Api;

[ApiController]
[Route("api/v1/tasks")]
public sealed class TasksController : ControllerBase
{
    private const string CorrelationHeader = "X-Correlation-Id";
    private const string OperationHeader = "X-Operation-Id";
    private readonly ITaskEmployeeIdentityHandoff _identityHandoff;
    private readonly ITaskEmployeeIdentityResolver _identityResolver;
    private readonly ITaskService _tasks;

    public TasksController(
        ITaskService tasks,
        ITaskEmployeeIdentityHandoff identityHandoff,
        ITaskEmployeeIdentityResolver identityResolver)
    {
        _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));
        _identityHandoff = identityHandoff ?? throw new ArgumentNullException(nameof(identityHandoff));
        _identityResolver = identityResolver ?? throw new ArgumentNullException(nameof(identityResolver));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TaskResponse>>> List(
        [FromQuery] bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var (resolved, employeeId) = await ResolveEmployeeIdAsync(cancellationToken);
        if (!resolved)
        {
            return Unauthorized();
        }

        var tasks = await _tasks.ListAsync(employeeId, includeArchived, cancellationToken);
        return Ok(tasks.Select(TaskResponseMapper.Map).ToArray());
    }

    [HttpGet("{taskId:guid}")]
    public async Task<ActionResult<TaskResponse>> Get(
        Guid taskId,
        [FromQuery] bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var (resolved, employeeId) = await ResolveEmployeeIdAsync(cancellationToken);
        if (!resolved)
        {
            return Unauthorized();
        }

        return Ok(TaskResponseMapper.Map(await _tasks.GetAsync(employeeId, taskId, includeArchived, cancellationToken)));
    }

    [HttpPost]
    public async Task<ActionResult<TaskResponse>> Create(
        [FromBody] CreateTaskRequest request,
        CancellationToken cancellationToken = default)
    {
        var employee = await ResolveEmployeeIdAsync(cancellationToken);
        if (!employee.Resolved)
        {
            return Unauthorized();
        }

        var result = await _tasks.CreateAsync(
            new CreateTaskCommand(
                employee.EmployeeId,
                request.Title ?? string.Empty,
                request.Description ?? string.Empty,
                request.Priority,
                request.DeadlineAt,
                request.TimeZoneId ?? string.Empty,
                request.AssigneeEmployeeIds,
                GetCorrelationId()),
            cancellationToken);
        return CreatedAtAction(nameof(Get), new { taskId = result.Id }, TaskResponseMapper.Map(result));
    }

    [HttpPatch("{taskId:guid}")]
    public async Task<ActionResult<TaskResponse>> Update(
        Guid taskId,
        [FromBody] UpdateTaskRequest request,
        CancellationToken cancellationToken = default)
    {
        var employee = await ResolveEmployeeIdAsync(cancellationToken);
        if (!employee.Resolved)
        {
            return Unauthorized();
        }

        var result = await _tasks.UpdateAsync(
            new UpdateTaskCommand(
                employee.EmployeeId,
                taskId,
                request.RowVersion,
                request.Title ?? string.Empty,
                request.Description ?? string.Empty,
                request.Priority,
                request.DeadlineAt,
                request.TimeZoneId ?? string.Empty,
                GetCorrelationId()),
            cancellationToken);
        return Ok(TaskResponseMapper.Map(result));
    }

    [HttpPost("{taskId:guid}/cancel")]
    public async Task<ActionResult<TaskResponse>> Cancel(
        Guid taskId,
        [FromBody] TaskMutationRequest request,
        CancellationToken cancellationToken = default)
    {
        var employee = await ResolveEmployeeIdAsync(cancellationToken);
        if (!employee.Resolved)
        {
            return Unauthorized();
        }

        var result = await _tasks.CancelAsync(
            new CancelTaskCommand(employee.EmployeeId, taskId, request.RowVersion, GetCorrelationId()),
            cancellationToken);
        return Ok(TaskResponseMapper.Map(result));
    }

    [HttpPost("{taskId:guid}/archive")]
    public async Task<ActionResult<TaskResponse>> Archive(
        Guid taskId,
        [FromBody] TaskMutationRequest request,
        CancellationToken cancellationToken = default)
    {
        var employee = await ResolveEmployeeIdAsync(cancellationToken);
        if (!employee.Resolved)
        {
            return Unauthorized();
        }

        var result = await _tasks.ArchiveAsync(
            new ArchiveTaskCommand(employee.EmployeeId, taskId, request.RowVersion, GetCorrelationId()),
            cancellationToken);
        return Ok(TaskResponseMapper.Map(result));
    }

    [HttpPost("{taskId:guid}/restore")]
    public async Task<ActionResult<TaskResponse>> Restore(
        Guid taskId,
        [FromBody] TaskMutationRequest request,
        CancellationToken cancellationToken = default)
    {
        var employee = await ResolveEmployeeIdAsync(cancellationToken);
        if (!employee.Resolved)
        {
            return Unauthorized();
        }

        var result = await _tasks.RestoreAsync(
            new RestoreTaskCommand(employee.EmployeeId, taskId, request.RowVersion, GetCorrelationId()),
            cancellationToken);
        return Ok(TaskResponseMapper.Map(result));
    }

    [HttpPost("{taskId:guid}/assignments/{assignmentId:guid}/accept")]
    public Task<ActionResult<TaskResponse>> Accept(
        Guid taskId,
        Guid assignmentId,
        [FromBody] TaskMutationRequest request,
        CancellationToken cancellationToken = default) =>
        Transition(
            (employeeId, operationId) => _tasks.AcceptAsync(
                new AcceptTaskAssignmentCommand(employeeId, taskId, assignmentId, request.RowVersion, operationId, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("{taskId:guid}/assignments/{assignmentId:guid}/reject")]
    public Task<ActionResult<TaskResponse>> Reject(
        Guid taskId,
        Guid assignmentId,
        [FromBody] TaskAssignmentRejectRequest request,
        CancellationToken cancellationToken = default) =>
        Transition(
            (employeeId, operationId) => _tasks.RejectAsync(
                new RejectTaskAssignmentCommand(employeeId, taskId, assignmentId, request.RowVersion, request.Reason ?? string.Empty, operationId, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("{taskId:guid}/assignments/{assignmentId:guid}/start")]
    public Task<ActionResult<TaskResponse>> Start(
        Guid taskId,
        Guid assignmentId,
        [FromBody] TaskMutationRequest request,
        CancellationToken cancellationToken = default) =>
        Transition(
            (employeeId, operationId) => _tasks.StartAsync(
                new StartTaskAssignmentCommand(employeeId, taskId, assignmentId, request.RowVersion, operationId, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("{taskId:guid}/assignments/{assignmentId:guid}/complete")]
    public Task<ActionResult<TaskResponse>> Complete(
        Guid taskId,
        Guid assignmentId,
        [FromBody] TaskMutationRequest request,
        CancellationToken cancellationToken = default) =>
        Transition(
            (employeeId, operationId) => _tasks.CompleteAsync(
                new CompleteTaskAssignmentCommand(employeeId, taskId, assignmentId, request.RowVersion, operationId, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("{taskId:guid}/assignments/{assignmentId:guid}/replace")]
    public async Task<ActionResult<TaskResponse>> Replace(
        Guid taskId,
        Guid assignmentId,
        [FromBody] TaskAssignmentReplaceRequest request,
        CancellationToken cancellationToken = default)
    {
        var employee = await ResolveEmployeeIdAsync(cancellationToken);
        if (!employee.Resolved)
        {
            return Unauthorized();
        }

        var result = await _tasks.ReplaceAsync(
            new ReplaceTaskAssignmentCommand(
                employee.EmployeeId,
                taskId,
                assignmentId,
                request.RowVersion,
                request.NewAssigneeEmployeeId,
                GetOperationId(),
                GetCorrelationId()),
            cancellationToken);
        return Ok(TaskResponseMapper.Map(result));
    }

    [HttpPost("{taskId:guid}/assignments/{assignmentId:guid}/withdraw")]
    public async Task<ActionResult<TaskResponse>> Withdraw(
        Guid taskId,
        Guid assignmentId,
        [FromBody] TaskMutationRequest request,
        CancellationToken cancellationToken = default)
    {
        var employee = await ResolveEmployeeIdAsync(cancellationToken);
        if (!employee.Resolved)
        {
            return Unauthorized();
        }

        var result = await _tasks.WithdrawAsync(
            new WithdrawTaskAssignmentCommand(
                employee.EmployeeId,
                taskId,
                assignmentId,
                request.RowVersion,
                GetOperationId(),
                GetCorrelationId()),
            cancellationToken);
        return Ok(TaskResponseMapper.Map(result));
    }

    private async Task<ActionResult<TaskResponse>> Transition(
        Func<Guid, Guid, Task<TaskSnapshot>> action,
        CancellationToken cancellationToken)
    {
        var employee = await ResolveEmployeeIdAsync(cancellationToken);
        if (!employee.Resolved)
        {
            return Unauthorized();
        }

        var result = await action(employee.EmployeeId, GetOperationId());
        return Ok(TaskResponseMapper.Map(result));
    }

    private Guid GetCorrelationId() =>
        Guid.TryParse(Request.Headers[CorrelationHeader].ToString(), out var correlationId)
            ? correlationId
            : Guid.NewGuid();

    private Guid GetOperationId()
    {
        if (!Guid.TryParse(Request.Headers[OperationHeader].ToString(), out var operationId)
            || operationId == Guid.Empty)
        {
            throw new TaskValidationException($"A valid {OperationHeader} header is required for assignment operations.");
        }

        return operationId;
    }

    private async Task<(bool Resolved, Guid EmployeeId)> ResolveEmployeeIdAsync(CancellationToken cancellationToken)
    {
        if (!_identityHandoff.TryGetExternalSubject(HttpContext, out var subject))
        {
            return (false, default);
        }

        var employeeId = await _identityResolver.ResolveAsync(subject, cancellationToken);
        return employeeId is null ? (false, default) : (true, employeeId.Value);
    }
}
