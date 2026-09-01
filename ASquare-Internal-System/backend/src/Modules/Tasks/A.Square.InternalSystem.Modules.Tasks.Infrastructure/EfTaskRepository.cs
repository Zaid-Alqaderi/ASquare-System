using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Tasks.Application;
using A.Square.InternalSystem.Modules.Tasks.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Modules.Tasks.Infrastructure;

public sealed class EfTaskRepository : ITaskRepository
{
    private readonly InternalSystemDbContext _dbContext;

    public EfTaskRepository(InternalSystemDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<IReadOnlyList<TaskItem>> ListAsync(
        TaskVisibilityScope visibility,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        IQueryable<TaskItem> query = Query(includeArchived);
        if (!visibility.IsGlobal)
        {
            var headDepartments = visibility.HeadDepartmentIds.ToArray();
            query = headDepartments.Length > 0
                ? query.Where(task => task.Assignments.Any(assignment =>
                    headDepartments.Contains(assignment.AssigneeDepartmentIdSnapshot ?? Guid.Empty)))
                : query.Where(task => task.Assignments.Any(assignment =>
                    assignment.AssigneeEmployeeId == visibility.EmployeeId));
        }

        return await query
            .OrderBy(task => task.DeadlineAt)
            .ThenBy(task => task.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<TaskItem?> FindAsync(
        Guid taskId,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        var query = Query(includeArchived).Where(task => task.Id == taskId);
        return await query.SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, Guid?>> GetActiveEmployeeDepartmentsAsync(
        IReadOnlyCollection<Guid> employeeIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(employeeIds);
        var ids = employeeIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, Guid?>();
        }

        var activeEmployees = await _dbContext.Employees
            .AsNoTracking()
            .Where(employee => ids.Contains(employee.Id) && employee.EmploymentStatus == EmploymentStatus.Active)
            .Select(employee => new
            {
                employee.Id,
                DepartmentId = _dbContext.EmployeeDepartmentMemberships
                    .Where(membership =>
                        membership.EmployeeId == employee.Id
                        && membership.EndedAt == null
                        && _dbContext.Departments.Any(department =>
                            department.Id == membership.DepartmentId && department.IsActive))
                    .Select(membership => (Guid?)membership.DepartmentId)
                    .SingleOrDefault(),
            })
            .ToListAsync(cancellationToken);
        return activeEmployees.ToDictionary(employee => employee.Id, employee => employee.DepartmentId);
    }

    public Task<bool> HasAssignmentOperationAsync(
        Guid assignmentId,
        Guid operationId,
        CancellationToken cancellationToken) =>
        _dbContext.TaskAssignmentStatusHistories
            .AsNoTracking()
            .AnyAsync(history => history.TaskAssignmentId == assignmentId && history.OperationId == operationId, cancellationToken);

    public async Task CreateAsync(
        TaskItem task,
        IReadOnlyCollection<TaskAssignment> assignments,
        IReadOnlyCollection<AuditEvent> auditEvents,
        CancellationToken cancellationToken)
    {
        _dbContext.Tasks.Add(task);
        _dbContext.TaskAssignments.AddRange(assignments);
        _dbContext.AuditEvents.AddRange(auditEvents);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(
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
        var task = await GetTrackedTaskAsync(taskId, cancellationToken);
        SetOriginalRowVersion(task, expectedRowVersion);
        task.Update(title, description, priority, deadlineAt, timeZoneId, updatedAt);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task CancelAsync(
        Guid taskId,
        long expectedRowVersion,
        Guid actorEmployeeId,
        DateTimeOffset cancelledAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var task = await GetTrackedTaskAsync(taskId, cancellationToken);
        SetOriginalRowVersion(task, expectedRowVersion);
        task.Cancel(actorEmployeeId, cancelledAt);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task ArchiveAsync(
        Guid taskId,
        long expectedRowVersion,
        DateTimeOffset archivedAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var task = await GetTrackedTaskAsync(taskId, cancellationToken);
        SetOriginalRowVersion(task, expectedRowVersion);
        task.Archive(archivedAt);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task RestoreAsync(
        Guid taskId,
        long expectedRowVersion,
        DateTimeOffset restoredAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var task = await GetTrackedTaskAsync(taskId, cancellationToken);
        SetOriginalRowVersion(task, expectedRowVersion);
        task.Restore(restoredAt);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task TransitionAssignmentAsync(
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
        var assignment = await GetTrackedAssignmentAsync(taskId, assignmentId, cancellationToken);
        if (assignment.Task.CancelledAt is not null)
        {
            throw new TaskAccessDeniedException();
        }

        SetOriginalRowVersion(assignment, expectedRowVersion);
        var versionBefore = assignment.RowVersion;
        var versionAfter = newStatus switch
        {
            TaskAssignmentStatus.Accepted => assignment.Accept(changedAt),
            TaskAssignmentStatus.Rejected => assignment.Reject(reason ?? string.Empty, changedAt),
            TaskAssignmentStatus.InProgress => assignment.Start(changedAt),
            TaskAssignmentStatus.Completed => assignment.Complete(changedAt),
            TaskAssignmentStatus.Withdrawn => assignment.Withdraw(actorEmployeeId, changedAt),
            _ => throw new TaskDomainException("The requested assignment transition is not supported."),
        };
        if (versionAfter != versionBefore + 1
            || history.VersionBefore != versionBefore
            || history.VersionAfter != assignment.RowVersion
            || history.NewStatus != newStatus)
        {
            throw new TaskDomainException("The assignment status history does not match the assignment transition.");
        }

        _dbContext.TaskAssignmentStatusHistories.Add(history);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task ReplaceAssignmentAsync(
        Guid taskId,
        Guid assignmentId,
        long expectedRowVersion,
        TaskAssignment replacementAssignment,
        TaskAssignmentStatusHistory history,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var assignment = await GetTrackedAssignmentAsync(taskId, assignmentId, cancellationToken);
        if (assignment.Task.CancelledAt is not null)
        {
            throw new TaskAccessDeniedException();
        }

        SetOriginalRowVersion(assignment, expectedRowVersion);
        var versionBefore = assignment.RowVersion;
        var versionAfter = assignment.ReplaceWith(replacementAssignment.Id);
        if (versionAfter != versionBefore + 1
            || history.VersionBefore != versionBefore
            || history.VersionAfter != assignment.RowVersion
            || history.NewStatus != TaskAssignmentStatus.Replaced)
        {
            throw new TaskDomainException("The assignment status history does not match the replacement.");
        }

        _dbContext.TaskAssignments.Add(replacementAssignment);
        _dbContext.TaskAssignmentStatusHistories.Add(history);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    private IQueryable<TaskItem> Query(bool includeArchived)
    {
        IQueryable<TaskItem> query = _dbContext.Tasks
            .AsNoTracking()
            .Include(task => task.Assignments)
            .AsQueryable();
        return includeArchived ? query : query.Where(task => task.ArchivedAt == null);
    }

    private async Task<TaskItem> GetTrackedTaskAsync(Guid taskId, CancellationToken cancellationToken) =>
        await _dbContext.Tasks.SingleOrDefaultAsync(task => task.Id == taskId, cancellationToken)
        ?? throw new TaskNotFoundException();

    private async Task<TaskAssignment> GetTrackedAssignmentAsync(
        Guid taskId,
        Guid assignmentId,
        CancellationToken cancellationToken) =>
        await _dbContext.TaskAssignments
            .Include(assignment => assignment.Task)
            .SingleOrDefaultAsync(
                assignment => assignment.Id == assignmentId && assignment.TaskId == taskId,
                cancellationToken)
        ?? throw new TaskNotFoundException();

    private void SetOriginalRowVersion(TaskItem task, long expectedRowVersion) =>
        _dbContext.Entry(task).Property(item => item.RowVersion).OriginalValue = expectedRowVersion;

    private void SetOriginalRowVersion(TaskAssignment assignment, long expectedRowVersion) =>
        _dbContext.Entry(assignment).Property(item => item.RowVersion).OriginalValue = expectedRowVersion;

    private async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new TaskConcurrencyException();
        }
        catch (DbUpdateException)
        {
            throw new TaskDependencyUnavailableException("Task persistence rejected the requested operation.");
        }
    }
}
