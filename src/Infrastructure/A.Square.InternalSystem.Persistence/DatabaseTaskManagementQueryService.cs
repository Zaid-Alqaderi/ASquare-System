using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.TaskManagement.Application;
using A.Square.InternalSystem.TaskManagement.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseTaskManagementQueryService(
    InternalSystemDbContext database,
    TimeProvider timeProvider) : ITaskManagementQueryService
{
    public async Task<TaskListResult> ListAsync(
        CurrentEmployeeAuthorizationContext caller,
        TaskListQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!TaskManagementFieldNormalization.TryGetSkipOffset(query.Page, query.PageSize, out var skip, out _))
        {
            return new TaskListResult([], query.Page, query.PageSize, 0);
        }

        var now = timeProvider.GetUtcNow();
        var visibleIds = await LoadVisibleTaskIdsAsync(caller, query.IncludeArchived, cancellationToken);
        if (visibleIds.Count == 0)
        {
            return new TaskListResult([], query.Page, query.PageSize, 0);
        }

        var tasks = await database.TaskItems
            .AsNoTracking()
            .Include(task => task.Assignments)
            .Where(task => visibleIds.Contains(task.Id))
            .ToListAsync(cancellationToken);

        IEnumerable<TaskItem> filtered = tasks;
        if (query.Priority is not null)
        {
            filtered = filtered.Where(task =>
                string.Equals(task.Priority, query.Priority, StringComparison.Ordinal));
        }

        if (query.AssignmentStatus is not null)
        {
            filtered = filtered.Where(task =>
                task.Assignments.Any(assignment =>
                    string.Equals(assignment.Status, query.AssignmentStatus, StringComparison.Ordinal)));
        }

        if (query.AssigneeEmployeeId is Guid assigneeId)
        {
            filtered = filtered.Where(task =>
                task.Assignments.Any(assignment => assignment.AssigneeEmployeeId == assigneeId));
        }

        if (query.DepartmentId is Guid departmentId)
        {
            filtered = filtered.Where(task =>
                task.Assignments.Any(assignment =>
                    assignment.AssigneeDepartmentIdSnapshot == departmentId));
        }

        if (query.DeadlineFrom is DateTimeOffset from)
        {
            filtered = filtered.Where(task => task.DeadlineAt >= from);
        }

        if (query.DeadlineTo is DateTimeOffset to)
        {
            filtered = filtered.Where(task => task.DeadlineAt <= to);
        }

        var materialised = filtered.ToList();
        if (query.TimelineStatus is not null)
        {
            materialised = materialised
                .Where(task =>
                    string.Equals(
                        TaskDerivedStatus.CalculateOverallTimeline(task, now),
                        query.TimelineStatus,
                        StringComparison.Ordinal))
                .ToList();
        }

        var totalCount = materialised.Count;
        var pageItems = materialised
            .OrderBy(task => task.DeadlineAt)
            .ThenBy(task => task.Id)
            .Skip(skip)
            .Take(query.PageSize)
            .Select(task => TaskManagementMapping.ToDetail(task, now))
            .ToArray();

        return new TaskListResult(pageItems, query.Page, query.PageSize, totalCount);
    }

    public async Task<TaskGetResult> GetByIdAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        CancellationToken cancellationToken = default)
    {
        var task = await LoadTaskAsync(taskId, asTracking: false, cancellationToken);
        if (task is null || !IsVisible(caller, task))
        {
            return new TaskGetResult.NotFound();
        }

        return new TaskGetResult.Success(TaskManagementMapping.ToDetail(task, timeProvider.GetUtcNow()));
    }

    private async Task<HashSet<Guid>> LoadVisibleTaskIdsAsync(
        CurrentEmployeeAuthorizationContext caller,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        if (!TaskManagementAuthorization.IsActive(caller))
        {
            return [];
        }

        if (TaskManagementAuthorization.IsCeo(caller) ||
            TaskManagementAuthorization.IsGlobalAdministration(caller))
        {
            var query = database.TaskItems.AsNoTracking().AsQueryable();
            if (!includeArchived)
            {
                query = query.Where(task => task.ArchivedAt == null);
            }

            return (await query.Select(task => task.Id).ToListAsync(cancellationToken)).ToHashSet();
        }

        var headScope = TaskManagementAuthorization.GetActiveHeadDepartmentIds(caller);
        var assignmentQuery = database.TaskAssignments.AsNoTracking().AsQueryable();
        var personal = assignmentQuery
            .Where(assignment => assignment.AssigneeEmployeeId == caller.EmployeeId)
            .Select(assignment => assignment.TaskId);
        IQueryable<Guid> departmentVisible = database.TaskAssignments
            .AsNoTracking()
            .Where(assignment =>
                assignment.AssigneeDepartmentIdSnapshot != null &&
                headScope.Contains(assignment.AssigneeDepartmentIdSnapshot.Value))
            .Select(assignment => assignment.TaskId);

        var ids = await personal.Union(departmentVisible).Distinct().ToListAsync(cancellationToken);
        if (ids.Count == 0)
        {
            return [];
        }

        var tasks = database.TaskItems.AsNoTracking().Where(task => ids.Contains(task.Id));
        if (!includeArchived)
        {
            tasks = tasks.Where(task => task.ArchivedAt == null);
        }

        return (await tasks.Select(task => task.Id).ToListAsync(cancellationToken)).ToHashSet();
    }

    internal static async Task<TaskItem?> LoadTaskAsync(
        InternalSystemDbContext database,
        Guid taskId,
        bool asTracking,
        CancellationToken cancellationToken)
    {
        var query = database.TaskItems.Include(task => task.Assignments).AsQueryable();
        if (!asTracking)
        {
            query = query.AsNoTracking();
        }

        return await query.SingleOrDefaultAsync(task => task.Id == taskId, cancellationToken);
    }

    private Task<TaskItem?> LoadTaskAsync(Guid taskId, bool asTracking, CancellationToken cancellationToken) =>
        LoadTaskAsync(database, taskId, asTracking, cancellationToken);

    internal static bool IsVisible(CurrentEmployeeAuthorizationContext caller, TaskItem task) =>
        TaskManagementAuthorization.CanViewTask(
            caller,
            task.CreatedByEmployeeId,
            task.Assignments
                .Select(assignment => (assignment.AssigneeEmployeeId, assignment.AssigneeDepartmentIdSnapshot))
                .ToArray());
}
