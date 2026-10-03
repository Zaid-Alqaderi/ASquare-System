using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Projects.Application;
using A.Square.InternalSystem.Projects.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// D-041: Projects writes only the allowlisted action codes below, all
/// Succeeded-only, none of them carrying the free-text fields other modules also keep out of Shared Audit
/// (a project's <c>name</c> never appears in a snapshot; a rename records only that "name" changed).
/// </summary>
internal static class SharedAuditProjectsSnapshotValidator
{
    private static readonly HashSet<string> RenameBeforeKeys = new(StringComparer.Ordinal) { "id" };
    private static readonly HashSet<string> CreatedAfterKeys = new(StringComparer.Ordinal)
        { "id", "owner_employee_id", "department_id", "status" };
    private static readonly HashSet<string> ProjectStatusCodes = new(ProjectStatuses.All, StringComparer.Ordinal);
    private static readonly HashSet<string> RenameAfterKeys = new(StringComparer.Ordinal) { "id", "changed_fields" };
    private static readonly HashSet<string> StatusLifecycleKeys = new(StringComparer.Ordinal) { "status" };
    private static readonly HashSet<string> ArchiveLifecycleKeys = new(StringComparer.Ordinal) { "archived_at" };
    private static readonly HashSet<string> ChangedFieldCodes =
        new(ProjectsAuditSnapshots.ChangedFieldCodes, StringComparer.Ordinal);

    private static readonly HashSet<string> MemberAddedBeforeKeys =
        new(StringComparer.Ordinal) { "employee_id" };
    private static readonly HashSet<string> MemberAddedAfterKeys =
        new(StringComparer.Ordinal) { "employee_id", "role" };

    private static readonly HashSet<string> MemberRemovedBeforeKeys =
        new(StringComparer.Ordinal) { "employee_id", "role" };
    private static readonly HashSet<string> MemberRemovedAfterKeys =
        new(StringComparer.Ordinal) { "removed_at" };

    private static readonly HashSet<string> CardMovedKeys =
        new(StringComparer.Ordinal) { "task_id", "column_id", "position" };

    private static readonly HashSet<string> ColumnAddedBeforeKeys =
        new(StringComparer.Ordinal) { "board_id" };
    private static readonly HashSet<string> ColumnAddedAfterKeys =
        new(StringComparer.Ordinal) { "board_id", "column_id", "order", "changed_fields" };

    private static readonly HashSet<string> ColumnRenamedBeforeKeys =
        new(StringComparer.Ordinal) { "column_id" };
    private static readonly HashSet<string> ColumnRenamedAfterKeys =
        new(StringComparer.Ordinal) { "column_id", "changed_fields" };

    private static readonly HashSet<string> ColumnsReorderedKeys =
        new(StringComparer.Ordinal) { "column_ids" };

    private static readonly HashSet<string> ColumnDeletedBeforeKeys =
        new(StringComparer.Ordinal) { "column_id", "order" };
    private static readonly HashSet<string> ColumnDeletedAfterKeys =
        new(StringComparer.Ordinal) { "column_id", "removed_at" };

    public static void Validate(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.ResourceType, ProjectsAuditCodes.ResourceTypeProject, StringComparison.Ordinal))
        {
            throw new ArgumentException("Projects audit events must use the Project resource type.", nameof(request));
        }

        switch (request.ActionCode)
        {
            case ProjectsAuditCodes.ProjectCreated:
                ValidateCreated(request);
                break;
            case ProjectsAuditCodes.ProjectRenamed:
                ValidateRenamed(request);
                break;
            case ProjectsAuditCodes.ProjectCancelled:
                ValidateCancelled(request);
                break;
            case ProjectsAuditCodes.ProjectArchived:
                ValidateArchiveLifecycle(request, expectArchivedAfter: true);
                break;
            case ProjectsAuditCodes.ProjectRestored:
                ValidateArchiveLifecycle(request, expectArchivedAfter: false);
                break;
            case ProjectsAuditCodes.ProjectMemberAdded:
                ValidateMemberAdded(request);
                break;
            case ProjectsAuditCodes.ProjectMemberRemoved:
                ValidateMemberRemoved(request);
                break;
            case ProjectsAuditCodes.ProjectCardMoved:
                ValidateCardMoved(request);
                break;
            case ProjectsAuditCodes.ProjectBoardColumnAdded:
                ValidateColumnAdded(request);
                break;
            case ProjectsAuditCodes.ProjectBoardColumnRenamed:
                ValidateColumnRenamed(request);
                break;
            case ProjectsAuditCodes.ProjectBoardColumnsReordered:
                ValidateColumnsReordered(request);
                break;
            case ProjectsAuditCodes.ProjectBoardColumnDeleted:
                ValidateColumnDeleted(request);
                break;
            default:
                throw new ArgumentException($"Unsupported Projects audit action '{request.ActionCode}'.", nameof(request));
        }
    }

    private static void ValidateCreated(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        EnsureProjectResourceId(request, ProjectsAuditCodes.ProjectCreated);
        if (request.BeforeSnapshot is not null || request.AfterSnapshot is null)
            throw new ArgumentException("ProjectCreated requires only an after snapshot.", nameof(request));
        var after = request.AfterSnapshot.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(after, CreatedAfterKeys, "project created after-snapshot");
        SharedAuditJsonPrimitives.EnsureUuid(SharedAuditJsonPrimitives.RequireProperty(after, "id", "project created after-snapshot"), "project created after-snapshot.id");
        SharedAuditJsonPrimitives.EnsureUuid(SharedAuditJsonPrimitives.RequireProperty(after, "owner_employee_id", "project created after-snapshot"), "project created after-snapshot.owner_employee_id");
        SharedAuditJsonPrimitives.EnsureNullableUuid(SharedAuditJsonPrimitives.RequireProperty(after, "department_id", "project created after-snapshot"), "project created after-snapshot.department_id");
        SharedAuditJsonPrimitives.EnsureStringAllowlist(
            SharedAuditJsonPrimitives.RequireProperty(after, "status", "project created after-snapshot"),
            "project created after-snapshot.status",
            ProjectStatusCodes);
    }

    private static void ValidateRenamed(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException("ProjectRenamed requires a project resource id.", nameof(request));
        }

        if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
        {
            throw new ArgumentException("ProjectRenamed requires before and after snapshots.", nameof(request));
        }

        var before = request.BeforeSnapshot.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(before, RenameBeforeKeys, "project rename before-snapshot");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(before, "id", "project rename before-snapshot"),
            "project rename before-snapshot.id");

        var after = request.AfterSnapshot.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(after, RenameAfterKeys, "project rename after-snapshot");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(after, "id", "project rename after-snapshot"),
            "project rename after-snapshot.id");
        var changed = SharedAuditJsonPrimitives.ReadChangedFields(
            SharedAuditJsonPrimitives.RequireProperty(after, "changed_fields", "project rename after-snapshot"),
            "project rename after-snapshot.changed_fields",
            ChangedFieldCodes);
        if (changed.Count == 0)
        {
            throw new ArgumentException("ProjectRenamed after snapshot requires nonempty changed_fields.");
        }
    }

    private static void ValidateCancelled(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        EnsureProjectResourceId(request, ProjectsAuditCodes.ProjectCancelled);
        EnsureBeforeAndAfter(request, ProjectsAuditCodes.ProjectCancelled);
        var before = request.BeforeSnapshot!.RootElement;
        var after = request.AfterSnapshot!.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(before, StatusLifecycleKeys, "project cancel before-snapshot");
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(after, StatusLifecycleKeys, "project cancel after-snapshot");
        SharedAuditJsonPrimitives.EnsureStringAllowlist(
            SharedAuditJsonPrimitives.RequireProperty(before, "status", "project cancel before-snapshot"),
            "project cancel before-snapshot.status",
            ProjectStatusCodes);
        var afterStatus = SharedAuditJsonPrimitives.RequireProperty(after, "status", "project cancel after-snapshot");
        SharedAuditJsonPrimitives.EnsureStringAllowlist(afterStatus, "project cancel after-snapshot.status", ProjectStatusCodes);
        if (!string.Equals(afterStatus.GetString(), ProjectStatuses.Cancelled, StringComparison.Ordinal))
        {
            throw new ArgumentException("ProjectCancelled after status must be Cancelled.", nameof(request));
        }
    }

    private static void ValidateArchiveLifecycle(
        SharedAuditEventAppendRequest request,
        bool expectArchivedAfter)
    {
        EnsureSucceeded(request);
        EnsureProjectResourceId(request, request.ActionCode);
        EnsureBeforeAndAfter(request, request.ActionCode);
        var before = request.BeforeSnapshot!.RootElement;
        var after = request.AfterSnapshot!.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(before, ArchiveLifecycleKeys, "project archive before-snapshot");
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(after, ArchiveLifecycleKeys, "project archive after-snapshot");
        var beforeValue = SharedAuditJsonPrimitives.RequireProperty(before, "archived_at", "project archive before-snapshot");
        var afterValue = SharedAuditJsonPrimitives.RequireProperty(after, "archived_at", "project archive after-snapshot");
        SharedAuditJsonPrimitives.EnsureNullableUtcInstant(beforeValue, "project archive before-snapshot.archived_at");
        SharedAuditJsonPrimitives.EnsureNullableUtcInstant(afterValue, "project archive after-snapshot.archived_at");
        if ((expectArchivedAfter && (beforeValue.ValueKind != JsonValueKind.Null || afterValue.ValueKind == JsonValueKind.Null)) ||
            (!expectArchivedAfter && (beforeValue.ValueKind == JsonValueKind.Null || afterValue.ValueKind != JsonValueKind.Null)))
        {
            throw new ArgumentException("Project archive lifecycle snapshots do not describe the requested transition.", nameof(request));
        }
    }

    private static void ValidateMemberAdded(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        EnsureProjectResourceId(request, ProjectsAuditCodes.ProjectMemberAdded);
        EnsureBeforeAndAfter(request, ProjectsAuditCodes.ProjectMemberAdded);

        var before = request.BeforeSnapshot!.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(before, MemberAddedBeforeKeys, "project member-added before-snapshot");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(before, "employee_id", "project member-added before-snapshot"),
            "project member-added before-snapshot.employee_id");

        var after = request.AfterSnapshot!.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(after, MemberAddedAfterKeys, "project member-added after-snapshot");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(after, "employee_id", "project member-added after-snapshot"),
            "project member-added after-snapshot.employee_id");
        SharedAuditJsonPrimitives.EnsureStringAllowlist(
            SharedAuditJsonPrimitives.RequireProperty(after, "role", "project member-added after-snapshot"),
            "project member-added after-snapshot.role",
            ProjectMemberRoleCodes);
    }

    private static void ValidateMemberRemoved(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException("ProjectMemberRemoved requires a project resource id.", nameof(request));
        }

        if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
        {
            throw new ArgumentException("ProjectMemberRemoved requires before and after snapshots.", nameof(request));
        }

        var before = request.BeforeSnapshot.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(before, MemberRemovedBeforeKeys, "project member-removed before-snapshot");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(before, "employee_id", "project member-removed before-snapshot"),
            "project member-removed before-snapshot.employee_id");
        SharedAuditJsonPrimitives.EnsureStringAllowlist(
            SharedAuditJsonPrimitives.RequireProperty(before, "role", "project member-removed before-snapshot"),
            "project member-removed before-snapshot.role",
            ProjectMemberRoleCodes);

        var after = request.AfterSnapshot.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(after, MemberRemovedAfterKeys, "project member-removed after-snapshot");
        SharedAuditJsonPrimitives.EnsureNullableUtcInstant(
            SharedAuditJsonPrimitives.RequireProperty(after, "removed_at", "project member-removed after-snapshot"),
            "project member-removed after-snapshot.removed_at");
    }

    private static void ValidateCardMoved(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException("ProjectCardMoved requires a project resource id.", nameof(request));
        }

        if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
        {
            throw new ArgumentException("ProjectCardMoved requires before and after snapshots.", nameof(request));
        }

        ValidateCardSnapshot(request.BeforeSnapshot.RootElement, "project card-moved before-snapshot");
        ValidateCardSnapshot(request.AfterSnapshot.RootElement, "project card-moved after-snapshot");
    }

    private static void ValidateCardSnapshot(JsonElement snapshot, string label)
    {
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(snapshot, CardMovedKeys, label);
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(snapshot, "task_id", label),
            $"{label}.task_id");
        SharedAuditJsonPrimitives.EnsureNullableUuid(
            SharedAuditJsonPrimitives.RequireProperty(snapshot, "column_id", label),
            $"{label}.column_id");

        var position = SharedAuditJsonPrimitives.RequireProperty(snapshot, "position", label);
        if (position.ValueKind != JsonValueKind.Number && position.ValueKind != JsonValueKind.Null)
        {
            throw new ArgumentException($"{label}.position must be a number or null.");
        }
    }

    private static void ValidateColumnAdded(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        EnsureProjectResourceId(request, ProjectsAuditCodes.ProjectBoardColumnAdded);
        EnsureBeforeAndAfter(request, ProjectsAuditCodes.ProjectBoardColumnAdded);

        var before = request.BeforeSnapshot!.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(before, ColumnAddedBeforeKeys, "project board-column-added before-snapshot");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(before, "board_id", "project board-column-added before-snapshot"),
            "project board-column-added before-snapshot.board_id");

        var after = request.AfterSnapshot!.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(after, ColumnAddedAfterKeys, "project board-column-added after-snapshot");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(after, "board_id", "project board-column-added after-snapshot"),
            "project board-column-added after-snapshot.board_id");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(after, "column_id", "project board-column-added after-snapshot"),
            "project board-column-added after-snapshot.column_id");
        SharedAuditJsonPrimitives.EnsureNonNegativeIntInRange(
            SharedAuditJsonPrimitives.RequireProperty(after, "order", "project board-column-added after-snapshot"),
            "project board-column-added after-snapshot.order",
            int.MaxValue);
        var changed = SharedAuditJsonPrimitives.ReadChangedFields(
            SharedAuditJsonPrimitives.RequireProperty(after, "changed_fields", "project board-column-added after-snapshot"),
            "project board-column-added after-snapshot.changed_fields",
            ChangedFieldCodes);
        if (changed.Count == 0)
        {
            throw new ArgumentException("ProjectBoardColumnAdded after snapshot requires nonempty changed_fields.");
        }
    }

    private static void ValidateColumnRenamed(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        EnsureProjectResourceId(request, ProjectsAuditCodes.ProjectBoardColumnRenamed);
        EnsureBeforeAndAfter(request, ProjectsAuditCodes.ProjectBoardColumnRenamed);

        var before = request.BeforeSnapshot!.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(before, ColumnRenamedBeforeKeys, "project board-column-renamed before-snapshot");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(before, "column_id", "project board-column-renamed before-snapshot"),
            "project board-column-renamed before-snapshot.column_id");

        var after = request.AfterSnapshot!.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(after, ColumnRenamedAfterKeys, "project board-column-renamed after-snapshot");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(after, "column_id", "project board-column-renamed after-snapshot"),
            "project board-column-renamed after-snapshot.column_id");
        var changed = SharedAuditJsonPrimitives.ReadChangedFields(
            SharedAuditJsonPrimitives.RequireProperty(after, "changed_fields", "project board-column-renamed after-snapshot"),
            "project board-column-renamed after-snapshot.changed_fields",
            ChangedFieldCodes);
        if (changed.Count == 0)
        {
            throw new ArgumentException("ProjectBoardColumnRenamed after snapshot requires nonempty changed_fields.");
        }
    }

    private static void ValidateColumnsReordered(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        EnsureProjectResourceId(request, ProjectsAuditCodes.ProjectBoardColumnsReordered);
        EnsureBeforeAndAfter(request, ProjectsAuditCodes.ProjectBoardColumnsReordered);

        ValidateColumnIdsSnapshot(request.BeforeSnapshot!.RootElement, "project board-columns-reordered before-snapshot");
        ValidateColumnIdsSnapshot(request.AfterSnapshot!.RootElement, "project board-columns-reordered after-snapshot");
    }

    private static void ValidateColumnIdsSnapshot(JsonElement snapshot, string label)
    {
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(snapshot, ColumnsReorderedKeys, label);
        var columnIds = SharedAuditJsonPrimitives.RequireProperty(snapshot, "column_ids", label);
        if (columnIds.ValueKind != JsonValueKind.Array)
        {
            throw new ArgumentException($"{label}.column_ids must be a JSON array.");
        }

        var count = 0;
        foreach (var item in columnIds.EnumerateArray())
        {
            SharedAuditJsonPrimitives.EnsureUuid(item, $"{label}.column_ids[{count}]");
            count++;
        }

        if (count == 0)
        {
            throw new ArgumentException($"{label}.column_ids must be non-empty.");
        }
    }

    private static void ValidateColumnDeleted(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        EnsureProjectResourceId(request, ProjectsAuditCodes.ProjectBoardColumnDeleted);
        EnsureBeforeAndAfter(request, ProjectsAuditCodes.ProjectBoardColumnDeleted);

        var before = request.BeforeSnapshot!.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(before, ColumnDeletedBeforeKeys, "project board-column-deleted before-snapshot");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(before, "column_id", "project board-column-deleted before-snapshot"),
            "project board-column-deleted before-snapshot.column_id");
        SharedAuditJsonPrimitives.EnsureNonNegativeIntInRange(
            SharedAuditJsonPrimitives.RequireProperty(before, "order", "project board-column-deleted before-snapshot"),
            "project board-column-deleted before-snapshot.order",
            int.MaxValue);

        var after = request.AfterSnapshot!.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(after, ColumnDeletedAfterKeys, "project board-column-deleted after-snapshot");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(after, "column_id", "project board-column-deleted after-snapshot"),
            "project board-column-deleted after-snapshot.column_id");
        SharedAuditJsonPrimitives.EnsureNullableUtcInstant(
            SharedAuditJsonPrimitives.RequireProperty(after, "removed_at", "project board-column-deleted after-snapshot"),
            "project board-column-deleted after-snapshot.removed_at");
    }

    private static void EnsureProjectResourceId(SharedAuditEventAppendRequest request, string actionCode)
    {
        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException($"{actionCode} requires a project resource id.", nameof(request));
        }
    }

    private static void EnsureBeforeAndAfter(SharedAuditEventAppendRequest request, string actionCode)
    {
        if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
        {
            throw new ArgumentException($"{actionCode} requires before and after snapshots.", nameof(request));
        }
    }

    private static readonly HashSet<string> ProjectMemberRoleCodes = new(StringComparer.Ordinal)
    {
        "Manager",
        "Member",
        "Viewer",
    };

    private static void EnsureSucceeded(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Succeeded, StringComparison.Ordinal))
        {
            throw new ArgumentException("Successful Projects audits must use Succeeded outcome.", nameof(request));
        }

        if (request.SnapshotSchemaVersion != ProjectsAuditCodes.SnapshotSchemaVersion)
        {
            throw new ArgumentException("Projects snapshot schema version must be 1.", nameof(request));
        }
    }
}
