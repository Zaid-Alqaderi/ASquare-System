using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Projects.Application;
using A.Square.InternalSystem.Projects.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseProjectsCommandService(
    InternalSystemDbContext database,
    ISharedAuditEventWriter auditWriter,
    TimeProvider timeProvider) : IProjectsCommandService
{
    private static readonly JsonSerializerOptions SnapshotOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    private const int MaxNameLength = 255;
    private const int MaxDescriptionLength = 4000;

    public async Task<ProjectCreateResult> CreateAsync(
        CurrentEmployeeAuthorizationContext caller,
        ProjectCreateDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        if (!ProjectsAuthorization.CanCreate(caller, document.DepartmentId)) return new ProjectCreateResult.Denied();

        var name = document.Name.Trim();
        if (name.Length is 0 or > MaxNameLength)
            return new ProjectCreateResult.ValidationFailed($"name must be nonempty and at most {MaxNameLength} characters.");

        var description = string.IsNullOrWhiteSpace(document.Description) ? null : document.Description.Trim();
        if (description?.Length > MaxDescriptionLength)
            return new ProjectCreateResult.ValidationFailed($"description must be at most {MaxDescriptionLength} characters.");
        if (document.StartDate is not null && document.EndDate is not null && document.EndDate < document.StartDate)
            return new ProjectCreateResult.ValidationFailed("endDate must be on or after startDate.");

        var owner = await database.Employees.AsNoTracking()
            .SingleOrDefaultAsync(employee => employee.Id == document.OwnerEmployeeId, cancellationToken);
        if (owner is null || owner.EmploymentStatus != EmploymentStatus.Active)
            return new ProjectCreateResult.ValidationFailed("ownerEmployeeId must refer to an active employee.");

        var headDepartments = ProjectsAuthorization.HeadDepartmentIds(caller);
        var headScopedCreate = !ProjectsAuthorization.CanManageAll(caller);
        if (headScopedCreate)
        {
            if (document.DepartmentId is not Guid headDepartmentId || !headDepartments.Contains(headDepartmentId))
                return new ProjectCreateResult.Denied();

            var ownerInDepartment = await database.EmployeeDepartmentMemberships.AsNoTracking()
                .AnyAsync(membership =>
                    membership.EmployeeId == owner.Id &&
                    membership.DepartmentId == headDepartmentId &&
                    membership.EndedAt == null,
                    cancellationToken);
            if (!ownerInDepartment)
                return new ProjectCreateResult.ValidationFailed(
                    "A HeadOfDepartment must choose an owner from the project's department.");
        }

        if (document.DepartmentId is not null)
        {
            var validDepartment = await database.Departments.AsNoTracking()
                .AnyAsync(department => department.Id == document.DepartmentId && department.IsActive, cancellationToken);
            if (!validDepartment)
                return new ProjectCreateResult.ValidationFailed("departmentId must refer to an active department.");
        }

        var creator = caller.EmployeeId == owner.Id
            ? owner
            : await database.Employees.AsNoTracking().SingleAsync(employee => employee.Id == caller.EmployeeId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var projectId = Guid.NewGuid();
        var project = new Project(projectId, name, description, owner.Id, document.DepartmentId, caller.EmployeeId,
            document.StartDate, document.EndDate, now, Guid.NewGuid());
        var board = new ProjectBoard(Guid.NewGuid(), projectId);

        database.Projects.Add(project);
        database.ProjectMembers.Add(new ProjectMember(projectId, owner.Id, ProjectMemberRoles.Manager));
        if (caller.EmployeeId != owner.Id)
            database.ProjectMembers.Add(new ProjectMember(projectId, caller.EmployeeId, ProjectMemberRoles.Manager));
        database.ProjectBoards.Add(board);
        database.ProjectBoardColumns.AddRange(board.CreateDefaultColumns(Guid.NewGuid));

        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                correlationId,
                caller.EmployeeId,
                ProjectsAuditCodes.ModuleCode,
                ProjectsAuditCodes.ProjectCreated,
                ProjectsAuditCodes.ResourceTypeProject,
                projectId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: null,
                AfterSnapshot: BuildSnapshot(new Dictionary<string, object?>
                {
                    ["id"] = projectId,
                    ["owner_employee_id"] = owner.Id,
                    ["department_id"] = document.DepartmentId,
                    ["status"] = project.Status,
                }),
                ProjectsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken);

        await database.SaveChangesAsync(cancellationToken);
        return new ProjectCreateResult.Success(new ProjectSummaryDto(
            project.Id,
            project.Name,
            project.Description,
            project.Status,
            Person(owner),
            project.DepartmentId,
            Person(creator),
            project.StartDate,
            project.EndDate,
            project.CreatedAt,
            project.ArchivedAt,
            project.RowVersion));
    }

    private static ProjectPersonRefDto Person(Employee employee)
    {
        var initials = new string(employee.DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(part => char.ToUpperInvariant(part[0])).ToArray());
        return new ProjectPersonRefDto(employee.Id, employee.DisplayName, initials.Length == 0 ? null : initials);
    }

    public async Task<ProjectPreAuthResult> EvaluateProjectMutationAccessAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectMutationKind kind,
        CancellationToken cancellationToken = default)
    {
        var exists = await database.Projects.AsNoTracking().AnyAsync(p => p.Id == projectId, cancellationToken);
        if (!exists)
        {
            return new ProjectPreAuthResult.NotFound();
        }

        var membership = await FindMembershipAsync(caller.EmployeeId, projectId, cancellationToken);
        return ProjectsAuthorization.CanManage(caller, membership)
            ? new ProjectPreAuthResult.Allowed()
            : new ProjectPreAuthResult.Denied();
    }

    public async Task<ProjectPreAuthResult> EvaluateTaskMoveAccessAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        CancellationToken cancellationToken = default)
    {
        var projectId = await database.TaskItems
            .AsNoTracking()
            .Where(task => task.Id == taskId)
            .Select(task => task.ProjectId)
            .SingleOrDefaultAsync(cancellationToken);
        if (projectId is null)
        {
            return new ProjectPreAuthResult.NotFound();
        }

        var membership = await FindMembershipAsync(caller.EmployeeId, projectId.Value, cancellationToken);
        return ProjectsAuthorization.CanManage(caller, membership)
            ? new ProjectPreAuthResult.Allowed()
            : new ProjectPreAuthResult.Denied();
    }

    public async Task<ProjectMutationResult> RenameAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectRenameDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        var project = await database.Projects.SingleOrDefaultAsync(p => p.Id == projectId, cancellationToken);
        if (project is null)
        {
            return new ProjectMutationResult.NotFound();
        }

        var membership = await FindMembershipAsync(caller.EmployeeId, projectId, cancellationToken);
        if (!ProjectsAuthorization.CanManage(caller, membership))
        {
            return new ProjectMutationResult.Denied();
        }

        if (project.RowVersion != document.RowVersion)
        {
            return new ProjectMutationResult.ConcurrencyConflict();
        }

        var trimmedName = document.Name.Trim();
        if (trimmedName.Length == 0 || trimmedName.Length > MaxNameLength)
        {
            return new ProjectMutationResult.ValidationFailed(
                $"name must be nonempty and at most {MaxNameLength} characters.");
        }

        project.Name = trimmedName;
        var now = timeProvider.GetUtcNow();

        // The audit event is added to the same change tracker as the rename, so ONE SaveChangesAsync below
        // persists both together - appending it after a separate, already-committed save would silently lose it.
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                correlationId,
                caller.EmployeeId,
                ProjectsAuditCodes.ModuleCode,
                ProjectsAuditCodes.ProjectRenamed,
                ProjectsAuditCodes.ResourceTypeProject,
                projectId,
                SharedAuditOutcomes.Succeeded,
                // The name itself is free text and never goes into the snapshot (same rule as every other module's
                // Updated action) - only that "name" is the field that changed.
                BeforeSnapshot: BuildSnapshot(new Dictionary<string, object?> { ["id"] = projectId }),
                AfterSnapshot: BuildSnapshot(new Dictionary<string, object?>
                {
                    ["id"] = projectId,
                    ["changed_fields"] = ProjectsAuditSnapshots.ChangedFieldCodes,
                }),
                ProjectsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ProjectMutationResult.ConcurrencyConflict();
        }

        return new ProjectMutationResult.Success();
    }

    public Task<ProjectMutationResult> CancelAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        ChangeLifecycleAsync(caller, projectId, document, correlationId, ProjectLifecycleAction.Cancel, cancellationToken);

    public Task<ProjectMutationResult> ArchiveAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        ChangeLifecycleAsync(caller, projectId, document, correlationId, ProjectLifecycleAction.Archive, cancellationToken);

    public Task<ProjectMutationResult> RestoreAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        ChangeLifecycleAsync(caller, projectId, document, correlationId, ProjectLifecycleAction.Restore, cancellationToken);

    private async Task<ProjectMutationResult> ChangeLifecycleAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectLifecycleDocument document,
        Guid correlationId,
        ProjectLifecycleAction action,
        CancellationToken cancellationToken)
    {
        var project = await database.Projects.SingleOrDefaultAsync(item => item.Id == projectId, cancellationToken);
        if (project is null)
        {
            return new ProjectMutationResult.NotFound();
        }

        var membership = await FindMembershipAsync(caller.EmployeeId, projectId, cancellationToken);
        if (!ProjectsAuthorization.CanManage(caller, membership))
        {
            return new ProjectMutationResult.Denied();
        }

        if (project.RowVersion != document.RowVersion)
        {
            return new ProjectMutationResult.ConcurrencyConflict();
        }

        var now = timeProvider.GetUtcNow();
        string actionCode;
        Dictionary<string, object?> before;
        Dictionary<string, object?> after;
        switch (action)
        {
            case ProjectLifecycleAction.Cancel:
                if (string.Equals(project.Status, ProjectStatuses.Cancelled, StringComparison.Ordinal))
                {
                    return new ProjectMutationResult.DomainConflict("The project is already cancelled.");
                }
                before = new Dictionary<string, object?> { ["status"] = project.Status };
                project.Cancel();
                after = new Dictionary<string, object?> { ["status"] = project.Status };
                actionCode = ProjectsAuditCodes.ProjectCancelled;
                break;
            case ProjectLifecycleAction.Archive:
                if (project.IsArchived)
                {
                    return new ProjectMutationResult.DomainConflict("The project is already archived.");
                }
                before = new Dictionary<string, object?> { ["archived_at"] = null };
                project.Archive(now);
                after = new Dictionary<string, object?> { ["archived_at"] = FormatInstant(project.ArchivedAt) };
                actionCode = ProjectsAuditCodes.ProjectArchived;
                break;
            case ProjectLifecycleAction.Restore:
                if (!project.IsArchived)
                {
                    return new ProjectMutationResult.DomainConflict("The project is not archived.");
                }
                before = new Dictionary<string, object?> { ["archived_at"] = FormatInstant(project.ArchivedAt) };
                project.Restore();
                after = new Dictionary<string, object?> { ["archived_at"] = null };
                actionCode = ProjectsAuditCodes.ProjectRestored;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, null);
        }

        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                correlationId,
                caller.EmployeeId,
                ProjectsAuditCodes.ModuleCode,
                actionCode,
                ProjectsAuditCodes.ResourceTypeProject,
                projectId,
                SharedAuditOutcomes.Succeeded,
                BuildSnapshot(before),
                BuildSnapshot(after),
                ProjectsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ProjectMutationResult.ConcurrencyConflict();
        }

        return new ProjectMutationResult.Success();
    }

    public async Task<ProjectMutationResult> AddMemberAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectAddMemberDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        var projectExists = await database.Projects.AsNoTracking().AnyAsync(p => p.Id == projectId, cancellationToken);
        if (!projectExists)
        {
            return new ProjectMutationResult.NotFound();
        }

        var callerMembership = await FindMembershipAsync(caller.EmployeeId, projectId, cancellationToken);
        if (!ProjectsAuthorization.CanManage(caller, callerMembership))
        {
            return new ProjectMutationResult.Denied();
        }

        if (!ProjectMemberRoles.All.Contains(document.Role))
        {
            return new ProjectMutationResult.ValidationFailed("role is invalid.");
        }

        var employeeExists = await database.Employees.AsNoTracking().AnyAsync(e => e.Id == document.EmployeeId, cancellationToken);
        if (!employeeExists)
        {
            return new ProjectMutationResult.ValidationFailed("employeeId does not refer to an existing employee.");
        }

        // The primary key is (project, employee); a previously-removed member's row is reused (Reinstate) rather
        // than inserting a duplicate - IgnoreQueryFilters sees a soft-deleted row the default query would hide.
        var existing = await database.ProjectMembers
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(m => m.ProjectId == projectId && m.EmployeeId == document.EmployeeId, cancellationToken);
        if (existing is not null && existing.IsActive)
        {
            return new ProjectMutationResult.ValidationFailed("This employee is already a member of the project.");
        }

        if (existing is not null)
        {
            existing.Reinstate(document.Role);
        }
        else
        {
            database.ProjectMembers.Add(new ProjectMember(projectId, document.EmployeeId, document.Role));
        }

        var now = timeProvider.GetUtcNow();

        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                correlationId,
                caller.EmployeeId,
                ProjectsAuditCodes.ModuleCode,
                ProjectsAuditCodes.ProjectMemberAdded,
                ProjectsAuditCodes.ResourceTypeProject,
                projectId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: BuildSnapshot(new Dictionary<string, object?> { ["employee_id"] = document.EmployeeId }),
                AfterSnapshot: BuildSnapshot(new Dictionary<string, object?>
                {
                    ["employee_id"] = document.EmployeeId,
                    ["role"] = document.Role,
                }),
                ProjectsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken);

        await database.SaveChangesAsync(cancellationToken);
        return new ProjectMutationResult.Success();
    }

    public async Task<ProjectMutationResult> RemoveMemberAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        Guid employeeId,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        var projectExists = await database.Projects.AsNoTracking().AnyAsync(p => p.Id == projectId, cancellationToken);
        if (!projectExists)
        {
            return new ProjectMutationResult.NotFound();
        }

        var callerMembership = await FindMembershipAsync(caller.EmployeeId, projectId, cancellationToken);
        if (!ProjectsAuthorization.CanManage(caller, callerMembership))
        {
            return new ProjectMutationResult.Denied();
        }

        var target = await database.ProjectMembers
            .SingleOrDefaultAsync(member => member.ProjectId == projectId && member.EmployeeId == employeeId, cancellationToken);
        if (target is null)
        {
            return new ProjectMutationResult.NotFound();
        }

        var removedAt = timeProvider.GetUtcNow();
        var previousRole = target.Role;
        target.Remove(removedAt);

        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                correlationId,
                caller.EmployeeId,
                ProjectsAuditCodes.ModuleCode,
                ProjectsAuditCodes.ProjectMemberRemoved,
                ProjectsAuditCodes.ResourceTypeProject,
                projectId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: BuildSnapshot(new Dictionary<string, object?>
                {
                    ["employee_id"] = employeeId,
                    ["role"] = previousRole,
                }),
                AfterSnapshot: BuildSnapshot(new Dictionary<string, object?> { ["removed_at"] = FormatInstant(removedAt) }),
                ProjectsAuditCodes.SnapshotSchemaVersion,
                removedAt),
            cancellationToken);

        await database.SaveChangesAsync(cancellationToken);
        return new ProjectMutationResult.Success();
    }

    public async Task<ProjectMutationResult> MoveCardAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        ProjectMoveCardDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        if (double.IsNaN(document.Position) || double.IsInfinity(document.Position))
        {
            return new ProjectMutationResult.ValidationFailed("position must be a finite number.");
        }

        var task = await database.TaskItems.SingleOrDefaultAsync(item => item.Id == taskId, cancellationToken);
        if (task is null || task.ProjectId is null)
        {
            return new ProjectMutationResult.NotFound();
        }

        var membership = await FindMembershipAsync(caller.EmployeeId, task.ProjectId.Value, cancellationToken);
        if (!ProjectsAuthorization.CanManage(caller, membership))
        {
            return new ProjectMutationResult.Denied();
        }

        var column = await database.ProjectBoardColumns
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == document.ColumnId, cancellationToken);
        if (column is null)
        {
            return new ProjectMutationResult.ValidationFailed("columnId does not refer to an existing board column.");
        }

        var board = await database.ProjectBoards
            .AsNoTracking()
            .SingleOrDefaultAsync(b => b.Id == column.BoardId, cancellationToken);
        if (board is null || board.ProjectId != task.ProjectId)
        {
            // D-040 / ProjectsModelConfigurationContributor: tasks.column_id must belong to the board of
            // tasks.project_id. No CHECK can express this, so it is this application-layer guard.
            return new ProjectMutationResult.DomainConflict(
                "The target column does not belong to this task's project board.");
        }

        var previousColumnId = task.ColumnId;
        var previousPosition = task.Position;
        task.ColumnId = document.ColumnId;
        task.Position = document.Position;
        var now = timeProvider.GetUtcNow();

        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                correlationId,
                caller.EmployeeId,
                ProjectsAuditCodes.ModuleCode,
                ProjectsAuditCodes.ProjectCardMoved,
                ProjectsAuditCodes.ResourceTypeProject,
                task.ProjectId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: BuildSnapshot(new Dictionary<string, object?>
                {
                    ["task_id"] = taskId,
                    ["column_id"] = previousColumnId,
                    ["position"] = previousPosition,
                }),
                AfterSnapshot: BuildSnapshot(new Dictionary<string, object?>
                {
                    ["task_id"] = taskId,
                    ["column_id"] = document.ColumnId,
                    ["position"] = document.Position,
                }),
                ProjectsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken);

        await database.SaveChangesAsync(cancellationToken);
        return new ProjectMutationResult.Success();
    }

    private const int MaxColumnNameLength = 100;

    public async Task<ProjectColumnMutationResult> AddColumnAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectAddColumnDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        var board = await database.ProjectBoards
            .AsNoTracking()
            .SingleOrDefaultAsync(b => b.ProjectId == projectId, cancellationToken);
        if (board is null)
        {
            return new ProjectColumnMutationResult.NotFound();
        }

        var membership = await FindMembershipAsync(caller.EmployeeId, projectId, cancellationToken);
        if (!ProjectsAuthorization.CanManage(caller, membership))
        {
            return new ProjectColumnMutationResult.Denied();
        }

        var trimmedName = document.Name.Trim();
        if (trimmedName.Length == 0 || trimmedName.Length > MaxColumnNameLength)
        {
            return new ProjectColumnMutationResult.ValidationFailed(
                $"name must be nonempty and at most {MaxColumnNameLength} characters.");
        }

        var maxOrder = await database.ProjectBoardColumns
            .Where(c => c.BoardId == board.Id)
            .MaxAsync(c => (int?)c.Order, cancellationToken) ?? -1;
        var column = new ProjectBoardColumn(Guid.NewGuid(), board.Id, trimmedName, maxOrder + 1, Guid.NewGuid());
        database.ProjectBoardColumns.Add(column);
        var now = timeProvider.GetUtcNow();

        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                correlationId,
                caller.EmployeeId,
                ProjectsAuditCodes.ModuleCode,
                ProjectsAuditCodes.ProjectBoardColumnAdded,
                ProjectsAuditCodes.ResourceTypeProject,
                projectId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: BuildSnapshot(new Dictionary<string, object?> { ["board_id"] = board.Id }),
                AfterSnapshot: BuildSnapshot(new Dictionary<string, object?>
                {
                    ["board_id"] = board.Id,
                    ["column_id"] = column.Id,
                    ["order"] = column.Order,
                    ["changed_fields"] = ProjectsAuditSnapshots.ChangedFieldCodes,
                }),
                ProjectsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken);

        await database.SaveChangesAsync(cancellationToken);
        return new ProjectColumnMutationResult.Success(
            new ProjectBoardColumnSummaryDto(column.Id, column.Name, column.Order, TaskCount: 0, column.RowVersion));
    }

    public async Task<ProjectColumnMutationResult> RenameColumnAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        Guid columnId,
        ProjectRenameColumnDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        var board = await database.ProjectBoards
            .AsNoTracking()
            .SingleOrDefaultAsync(b => b.ProjectId == projectId, cancellationToken);
        if (board is null)
        {
            return new ProjectColumnMutationResult.NotFound();
        }

        var membership = await FindMembershipAsync(caller.EmployeeId, projectId, cancellationToken);
        if (!ProjectsAuthorization.CanManage(caller, membership))
        {
            return new ProjectColumnMutationResult.Denied();
        }

        // Scoped to this project's own board - a columnId belonging to a different project's board 404s here
        // exactly like one that does not exist at all, never leaking its existence.
        var column = await database.ProjectBoardColumns
            .SingleOrDefaultAsync(c => c.Id == columnId && c.BoardId == board.Id, cancellationToken);
        if (column is null)
        {
            return new ProjectColumnMutationResult.NotFound();
        }

        if (column.RowVersion != document.RowVersion)
        {
            return new ProjectColumnMutationResult.ConcurrencyConflict();
        }

        var trimmedName = document.Name.Trim();
        if (trimmedName.Length == 0 || trimmedName.Length > MaxColumnNameLength)
        {
            return new ProjectColumnMutationResult.ValidationFailed(
                $"name must be nonempty and at most {MaxColumnNameLength} characters.");
        }

        column.Name = trimmedName;
        var now = timeProvider.GetUtcNow();

        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                correlationId,
                caller.EmployeeId,
                ProjectsAuditCodes.ModuleCode,
                ProjectsAuditCodes.ProjectBoardColumnRenamed,
                ProjectsAuditCodes.ResourceTypeProject,
                projectId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: BuildSnapshot(new Dictionary<string, object?> { ["column_id"] = columnId }),
                AfterSnapshot: BuildSnapshot(new Dictionary<string, object?>
                {
                    ["column_id"] = columnId,
                    ["changed_fields"] = ProjectsAuditSnapshots.ChangedFieldCodes,
                }),
                ProjectsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ProjectColumnMutationResult.ConcurrencyConflict();
        }

        // The rotated RowVersion is returned so the caller never has to guess it (unlike the project-level rename
        // flow, whose current frontend caller incorrectly re-sends the pre-rename value - do not copy that here).
        return new ProjectColumnMutationResult.Success(
            new ProjectBoardColumnSummaryDto(column.Id, column.Name, column.Order, TaskCount: 0, column.RowVersion));
    }

    public async Task<ProjectReorderColumnsResult> ReorderColumnsAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectReorderColumnsDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        var board = await database.ProjectBoards
            .AsNoTracking()
            .SingleOrDefaultAsync(b => b.ProjectId == projectId, cancellationToken);
        if (board is null)
        {
            return new ProjectReorderColumnsResult.NotFound();
        }

        var membership = await FindMembershipAsync(caller.EmployeeId, projectId, cancellationToken);
        if (!ProjectsAuthorization.CanManage(caller, membership))
        {
            return new ProjectReorderColumnsResult.Denied();
        }

        var columns = await database.ProjectBoardColumns
            .Where(c => c.BoardId == board.Id)
            .ToListAsync(cancellationToken);

        var requestedIds = document.ColumnIds;
        var currentIds = columns.Select(c => c.Id).ToHashSet();
        if (requestedIds.Count != currentIds.Count ||
            requestedIds.Distinct().Count() != requestedIds.Count ||
            !requestedIds.All(currentIds.Contains))
        {
            // A concurrent add/delete between the client's read and this write changes the set, which is rejected
            // here rather than partially applied - this full-set check IS the concurrency guard for reordering.
            return new ProjectReorderColumnsResult.ValidationFailed(
                "columnIds must include every current board column exactly once.");
        }

        var beforeOrder = columns.OrderBy(c => c.Order).Select(c => c.Id).ToArray();
        var byId = columns.ToDictionary(c => c.Id);
        for (var index = 0; index < requestedIds.Count; index++)
        {
            byId[requestedIds[index]].Order = index;
        }

        var now = timeProvider.GetUtcNow();

        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                correlationId,
                caller.EmployeeId,
                ProjectsAuditCodes.ModuleCode,
                ProjectsAuditCodes.ProjectBoardColumnsReordered,
                ProjectsAuditCodes.ResourceTypeProject,
                projectId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: BuildSnapshot(new Dictionary<string, object?> { ["column_ids"] = beforeOrder }),
                AfterSnapshot: BuildSnapshot(new Dictionary<string, object?> { ["column_ids"] = requestedIds }),
                ProjectsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken);

        await database.SaveChangesAsync(cancellationToken);

        return new ProjectReorderColumnsResult.Success(
            columns
                .OrderBy(c => c.Order)
                .Select(c => new ProjectBoardColumnSummaryDto(c.Id, c.Name, c.Order, TaskCount: 0, c.RowVersion))
                .ToArray());
    }

    public async Task<ProjectMutationResult> DeleteColumnAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        Guid columnId,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        var board = await database.ProjectBoards
            .AsNoTracking()
            .SingleOrDefaultAsync(b => b.ProjectId == projectId, cancellationToken);
        if (board is null)
        {
            return new ProjectMutationResult.NotFound();
        }

        var membership = await FindMembershipAsync(caller.EmployeeId, projectId, cancellationToken);
        if (!ProjectsAuthorization.CanManage(caller, membership))
        {
            return new ProjectMutationResult.Denied();
        }

        var column = await database.ProjectBoardColumns
            .SingleOrDefaultAsync(c => c.Id == columnId && c.BoardId == board.Id, cancellationToken);
        if (column is null)
        {
            return new ProjectMutationResult.NotFound();
        }

        var activeTaskCount = await database.TaskItems
            .CountAsync(t => t.ColumnId == columnId && t.ArchivedAt == null && t.CancelledAt == null, cancellationToken);
        if (activeTaskCount > 0)
        {
            return new ProjectMutationResult.DomainConflict(
                "This column still has active tasks; move or archive them before deleting the column.");
        }

        var remainingColumns = await database.ProjectBoardColumns
            .CountAsync(c => c.BoardId == board.Id, cancellationToken);
        if (remainingColumns <= 1)
        {
            return new ProjectMutationResult.DomainConflict("A board must keep at least one column.");
        }

        var previousOrder = column.Order;
        var removedAt = timeProvider.GetUtcNow();
        column.Remove(removedAt);

        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                correlationId,
                caller.EmployeeId,
                ProjectsAuditCodes.ModuleCode,
                ProjectsAuditCodes.ProjectBoardColumnDeleted,
                ProjectsAuditCodes.ResourceTypeProject,
                projectId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: BuildSnapshot(new Dictionary<string, object?>
                {
                    ["column_id"] = columnId,
                    ["order"] = previousOrder,
                }),
                AfterSnapshot: BuildSnapshot(new Dictionary<string, object?>
                {
                    ["column_id"] = columnId,
                    ["removed_at"] = FormatInstant(removedAt),
                }),
                ProjectsAuditCodes.SnapshotSchemaVersion,
                removedAt),
            cancellationToken);

        await database.SaveChangesAsync(cancellationToken);
        return new ProjectMutationResult.Success();
    }

    private Task<ProjectMember?> FindMembershipAsync(Guid employeeId, Guid projectId, CancellationToken cancellationToken) =>
        database.ProjectMembers
            .AsNoTracking()
            .SingleOrDefaultAsync(member => member.ProjectId == projectId && member.EmployeeId == employeeId, cancellationToken);

    private static JsonDocument BuildSnapshot(Dictionary<string, object?> payload) =>
        JsonSerializer.SerializeToDocument(payload, SnapshotOptions);

    // Exactly 7 fractional digits (lowercase f), not FFFFFFF: SharedAuditJsonPrimitives.EnsureNullableUtcInstant
    // parses with TryParseExact against a fixed-width format, and uppercase F trims trailing zeros, which fails
    // that exact-match parse whenever a timestamp's fractional seconds happen to end in zero.
    private static string? FormatInstant(DateTimeOffset? value) =>
        value?.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'");

    private enum ProjectLifecycleAction
    {
        Cancel,
        Archive,
        Restore,
    }
}
