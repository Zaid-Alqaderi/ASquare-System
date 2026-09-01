using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Tasks.Application;
using A.Square.InternalSystem.Modules.Tasks.Domain;

namespace A.Square.InternalSystem.Feature9.Tests;

internal sealed class TestTaskAuthorization : ITaskAuthorization
{
    private readonly Dictionary<Guid, TaskAuthorizationSnapshot> _actors = [];

    public void Add(
        Guid employeeId,
        bool isActive = true,
        bool isCeo = false,
        bool isGlobalAdministrator = false,
        params Guid[] headDepartmentIds) =>
        _actors[employeeId] = new TaskAuthorizationSnapshot(
            employeeId,
            isActive,
            isCeo,
            isGlobalAdministrator,
            headDepartmentIds.ToHashSet());

    public Task<TaskAuthorizationSnapshot?> GetAsync(Guid employeeId, CancellationToken cancellationToken) =>
        Task.FromResult<TaskAuthorizationSnapshot?>(_actors.GetValueOrDefault(employeeId));
}

internal sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

internal sealed class TestTaskArchivedAccessPolicy(bool allow) : ITaskArchivedAccessPolicy
{
    public bool CanViewArchived(TaskAuthorizationSnapshot actor) => allow;
}

internal sealed class TestTaskRepository : ITaskRepository
{
    private readonly Dictionary<Guid, TaskItem> _tasks = [];
    private readonly Dictionary<Guid, Guid?> _activeDepartments = [];
    private readonly HashSet<(Guid AssignmentId, Guid OperationId)> _operations = [];

    public List<AuditEvent> Audits { get; } = [];

    public List<TaskAssignmentStatusHistory> Histories { get; } = [];

    public bool FindCalled { get; private set; }

    public void SetActiveDepartment(Guid employeeId, Guid? departmentId) =>
        _activeDepartments[employeeId] = departmentId;

    public Task<IReadOnlyList<TaskItem>> ListAsync(
        TaskVisibilityScope visibility,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        var query = _tasks.Values.Where(task =>
            includeArchived || task.ArchivedAt is null);
        if (!visibility.IsGlobal)
        {
            query = query.Where(task => task.Assignments.Any(assignment =>
                assignment.AssigneeEmployeeId == visibility.EmployeeId
                || (assignment.AssigneeDepartmentIdSnapshot is not null
                    && visibility.HeadDepartmentIds.Contains(assignment.AssigneeDepartmentIdSnapshot.Value))));
        }

        return Task.FromResult<IReadOnlyList<TaskItem>>(query.ToArray());
    }

    public Task<TaskItem?> FindAsync(Guid taskId, bool includeArchived, CancellationToken cancellationToken)
    {
        FindCalled = true;
        _tasks.TryGetValue(taskId, out var task);
        if (!includeArchived && task?.ArchivedAt is not null)
        {
            task = null;
        }

        return Task.FromResult(task);
    }

    public Task<IReadOnlyDictionary<Guid, Guid?>> GetActiveEmployeeDepartmentsAsync(
        IReadOnlyCollection<Guid> employeeIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, Guid?>>(
            employeeIds
                .Distinct()
                .Where(_activeDepartments.ContainsKey)
                .ToDictionary(id => id, id => _activeDepartments[id]));

    public Task<bool> HasAssignmentOperationAsync(Guid assignmentId, Guid operationId, CancellationToken cancellationToken) =>
        Task.FromResult(_operations.Contains((assignmentId, operationId)));

    public Task CreateAsync(
        TaskItem task,
        IReadOnlyCollection<TaskAssignment> assignments,
        IReadOnlyCollection<AuditEvent> auditEvents,
        CancellationToken cancellationToken)
    {
        _tasks.Add(task.Id, task);
        Audits.AddRange(auditEvents);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(
        Guid taskId,
        long expectedRowVersion,
        string title,
        string description,
        TaskPriority priority,
        DateTimeOffset deadlineAt,
        string timeZoneId,
        DateTimeOffset updatedAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var task = Require(taskId);
        EnsureVersion(task.RowVersion, expectedRowVersion);
        task.Update(title, description, priority, deadlineAt, timeZoneId, updatedAt);
        Audits.Add(auditEvent);
        return Task.CompletedTask;
    }

    public Task CancelAsync(
        Guid taskId,
        long expectedRowVersion,
        Guid actorEmployeeId,
        DateTimeOffset cancelledAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var task = Require(taskId);
        EnsureVersion(task.RowVersion, expectedRowVersion);
        task.Cancel(actorEmployeeId, cancelledAt);
        Audits.Add(auditEvent);
        return Task.CompletedTask;
    }

    public Task ArchiveAsync(Guid taskId, long expectedRowVersion, DateTimeOffset archivedAt, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        var task = Require(taskId);
        EnsureVersion(task.RowVersion, expectedRowVersion);
        task.Archive(archivedAt);
        Audits.Add(auditEvent);
        return Task.CompletedTask;
    }

    public Task RestoreAsync(Guid taskId, long expectedRowVersion, DateTimeOffset restoredAt, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        var task = Require(taskId);
        EnsureVersion(task.RowVersion, expectedRowVersion);
        task.Restore(restoredAt);
        Audits.Add(auditEvent);
        return Task.CompletedTask;
    }

    public Task TransitionAssignmentAsync(
        Guid taskId,
        Guid assignmentId,
        long expectedRowVersion,
        TaskAssignmentStatus newStatus,
        string? reason,
        Guid actorEmployeeId,
        Guid operationId,
        DateTimeOffset changedAt,
        TaskAssignmentStatusHistory history,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var assignment = RequireAssignment(taskId, assignmentId);
        EnsureVersion(assignment.RowVersion, expectedRowVersion);
        var versionBefore = assignment.RowVersion;
        _ = newStatus switch
        {
            TaskAssignmentStatus.Accepted => assignment.Accept(changedAt),
            TaskAssignmentStatus.Rejected => assignment.Reject(reason ?? string.Empty, changedAt),
            TaskAssignmentStatus.InProgress => assignment.Start(changedAt),
            TaskAssignmentStatus.Completed => assignment.Complete(changedAt),
            TaskAssignmentStatus.Withdrawn => assignment.Withdraw(actorEmployeeId, changedAt),
            _ => throw new TaskDomainException("Unsupported test transition."),
        };
        EnsureVersion(history.VersionBefore, versionBefore);
        EnsureVersion(history.VersionAfter, assignment.RowVersion);
        _operations.Add((assignmentId, operationId));
        Histories.Add(history);
        Audits.Add(auditEvent);
        return Task.CompletedTask;
    }

    public Task ReplaceAssignmentAsync(
        Guid taskId,
        Guid assignmentId,
        long expectedRowVersion,
        TaskAssignment replacementAssignment,
        TaskAssignmentStatusHistory history,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var assignment = RequireAssignment(taskId, assignmentId);
        EnsureVersion(assignment.RowVersion, expectedRowVersion);
        var versionBefore = assignment.RowVersion;
        assignment.ReplaceWith(replacementAssignment.Id);
        EnsureVersion(history.VersionBefore, versionBefore);
        EnsureVersion(history.VersionAfter, assignment.RowVersion);
        Require(taskId).Assignments.Add(replacementAssignment);
        _operations.Add((assignmentId, history.OperationId));
        Histories.Add(history);
        Audits.Add(auditEvent);
        return Task.CompletedTask;
    }

    private TaskItem Require(Guid taskId) =>
        _tasks.TryGetValue(taskId, out var task) ? task : throw new TaskNotFoundException();

    private TaskAssignment RequireAssignment(Guid taskId, Guid assignmentId) =>
        Require(taskId).Assignments.SingleOrDefault(assignment => assignment.Id == assignmentId)
        ?? throw new TaskNotFoundException();

    private static void EnsureVersion(long actual, long expected)
    {
        if (actual != expected)
        {
            throw new TaskConcurrencyException();
        }
    }
}
