using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Tasks.Domain;

namespace A.Square.InternalSystem.Modules.Tasks.Application;

public static class TaskRoleCodes
{
    public const string ChiefExecutiveOfficer = "CEO";
    public const string GlobalAdministration = "Administration";
    public const string HeadOfDepartment = "HeadOfDepartment";
}

public sealed record TaskAuthorizationSnapshot(
    Guid EmployeeId,
    bool IsActive,
    bool IsCeo,
    bool IsGlobalAdministrator,
    IReadOnlySet<Guid> HeadDepartmentIds);

public interface ITaskAuthorization
{
    Task<TaskAuthorizationSnapshot?> GetAsync(Guid employeeId, CancellationToken cancellationToken);
}

public interface ITaskEmployeeIdentityResolver
{
    Task<Guid?> ResolveAsync(ExternalIdentitySubject subject, CancellationToken cancellationToken);
}

public sealed record TaskVisibilityScope(
    Guid EmployeeId,
    bool IsGlobal,
    IReadOnlySet<Guid> HeadDepartmentIds);

public interface ITaskArchivedAccessPolicy
{
    bool CanViewArchived(TaskAuthorizationSnapshot actor);
}

/// <summary>
/// Archive visibility is not assigned to a specific actor in the Task requirements.
/// Reads therefore remain fail closed until that rule is approved.
/// </summary>
public sealed class PendingTaskArchivedAccessPolicy : ITaskArchivedAccessPolicy
{
    public bool CanViewArchived(TaskAuthorizationSnapshot actor) => false;
}

public interface ITaskRepository
{
    Task<IReadOnlyList<TaskItem>> ListAsync(
        TaskVisibilityScope visibility,
        bool includeArchived,
        CancellationToken cancellationToken);

    Task<TaskItem?> FindAsync(
        Guid taskId,
        bool includeArchived,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, Guid?>> GetActiveEmployeeDepartmentsAsync(
        IReadOnlyCollection<Guid> employeeIds,
        CancellationToken cancellationToken);

    Task<bool> HasAssignmentOperationAsync(
        Guid assignmentId,
        Guid operationId,
        CancellationToken cancellationToken);

    Task CreateAsync(
        TaskItem task,
        IReadOnlyCollection<TaskAssignment> assignments,
        IReadOnlyCollection<AuditEvent> auditEvents,
        CancellationToken cancellationToken);

    Task UpdateAsync(
        Guid taskId,
        long expectedRowVersion,
        string title,
        string description,
        TaskPriority priority,
        DateTimeOffset deadlineAt,
        string timeZoneId,
        DateTimeOffset updatedAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task CancelAsync(
        Guid taskId,
        long expectedRowVersion,
        Guid actorEmployeeId,
        DateTimeOffset cancelledAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task ArchiveAsync(
        Guid taskId,
        long expectedRowVersion,
        DateTimeOffset archivedAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task RestoreAsync(
        Guid taskId,
        long expectedRowVersion,
        DateTimeOffset restoredAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task TransitionAssignmentAsync(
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
        CancellationToken cancellationToken);

    Task ReplaceAssignmentAsync(
        Guid taskId,
        Guid assignmentId,
        long expectedRowVersion,
        TaskAssignment replacementAssignment,
        TaskAssignmentStatusHistory history,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);
}
