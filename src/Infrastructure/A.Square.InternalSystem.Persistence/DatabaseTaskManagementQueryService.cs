using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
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
        var visibleIds = await LoadVisibleTaskIdsAsync(caller, query.IncludeArchived, query.ProjectId, cancellationToken);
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
        if (query.ProjectId is Guid onlyProjectId)
        {
            filtered = filtered.Where(task => task.ProjectId == onlyProjectId);
        }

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
        if (task is null)
        {
            return new TaskGetResult.NotFound();
        }

        var visible = IsVisible(caller, task) ||
            (task.ProjectId is Guid projectId && await CanViewProjectAsync(caller, projectId, cancellationToken));
        if (!visible)
        {
            return new TaskGetResult.NotFound();
        }

        return new TaskGetResult.Success(TaskManagementMapping.ToDetail(task, timeProvider.GetUtcNow()));
    }

    /// <summary>
    /// D-041: a task on a project's board is visible to any authorized member of that project even when they hold
    /// no personal assignment on it — the board shows the whole board, not just "my cards". Central Persistence
    /// reads Projects' tables directly here (same convention as the Organization/Employee cross-module reads
    /// elsewhere in this class), rather than adding a dependency from TaskManagement.Application on Projects.
    /// </summary>
    private async Task<bool> CanViewProjectAsync(CurrentEmployeeAuthorizationContext caller, Guid projectId, CancellationToken cancellationToken)
    {
        if (TaskManagementAuthorization.CanViewAllTasks(caller) ||
            caller.HasPermission(PermissionCodes.Projects.ViewAll) ||
            caller.HasPermission(PermissionCodes.Projects.ManageAll))
        {
            return true;
        }

        return await database.ProjectMembers
            .AsNoTracking()
            .AnyAsync(member => member.ProjectId == projectId && member.EmployeeId == caller.EmployeeId, cancellationToken);
    }

    private async Task<HashSet<Guid>> LoadVisibleTaskIdsAsync(
        CurrentEmployeeAuthorizationContext caller,
        bool includeArchived,
        Guid? projectId,
        CancellationToken cancellationToken)
    {
        if (!TaskManagementAuthorization.IsActive(caller))
        {
            return [];
        }

        if (TaskManagementAuthorization.CanViewAllTasks(caller))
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

        var ids = (await personal.Union(departmentVisible).Distinct().ToListAsync(cancellationToken)).ToHashSet();

        // D-041: an active member of the requested project sees every task on that project's board, not only
        // their own. Scoped to `projectId` (never a blanket "every project I'm on") so this never widens visibility
        // for a plain, unfiltered task list.
        if (projectId is Guid scopedProjectId &&
            await CanViewProjectAsync(caller, scopedProjectId, cancellationToken))
        {
            var projectTaskIds = await database.TaskItems
                .AsNoTracking()
                .Where(task => task.ProjectId == scopedProjectId)
                .Select(task => task.Id)
                .ToListAsync(cancellationToken);
            ids.UnionWith(projectTaskIds);
        }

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
