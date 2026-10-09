using System.Text.Json;
using System.Text.Json.Serialization;
using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Organization.Domain;

public enum EmploymentStatus
{
    PendingOnboarding,
    Active,
    Deactivated,
}

public enum Gender
{
    Female,
    Male,
}

public sealed class Department : IOptimisticallyConcurrent
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NormalizedCode { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid RowVersion { get; set; }
}

public sealed class Employee : IOptimisticallyConcurrent
{
    public Guid Id { get; set; }
    public string EmployeeNumber { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string WorkEmail { get; set; } = string.Empty;
    public string NormalizedWorkEmail { get; set; } = string.Empty;
    public Gender? Gender { get; set; }
    public EmploymentStatus EmploymentStatus { get; set; }
    public DateTimeOffset HiredAt { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }
    public DateTimeOffset? DeactivatedAt { get; set; }
    public Guid? CreatedByEmployeeId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid RowVersion { get; set; }
}

public sealed class EmployeeIdentityLink
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string IdentityProvider { get; set; } = string.Empty;
    public string? TenantId { get; set; }
    public string SubjectId { get; set; } = string.Empty;
    public DateTimeOffset LinkedAt { get; set; }
    public DateTimeOffset? UnlinkedAt { get; set; }
    public Guid? LinkedByEmployeeId { get; set; }
}

public sealed class EmployeeJobAssignment
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string JobTitle { get; set; } = string.Empty;
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public string ChangeReason { get; set; } = string.Empty;
    public Guid AssignedByEmployeeId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class EmployeeDepartmentMembership
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid DepartmentId { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public Guid AssignedByEmployeeId { get; set; }
    public string? ChangeReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class Role
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NormalizedCode { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
}

public sealed class EmployeeRoleAssignment
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid RoleId { get; set; }
    public Guid? ScopeDepartmentId { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public Guid AssignedByEmployeeId { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class OrganizationalGroup : IOptimisticallyConcurrent
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NormalizedCode { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public bool IsSystem { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid? DeletedByEmployeeId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid RowVersion { get; set; }
}

/// <summary>Seeded reference catalog row (D-042); generated from <c>PermissionCodes.All</c>.</summary>
public sealed class Permission
{
    public string Code { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

/// <summary>Dated committee-level permission grant (D-042). Revoked, never deleted.</summary>
public sealed class OrganizationalGroupPermissionGrant
{
    public Guid Id { get; set; }
    public Guid OrganizationalGroupId { get; set; }
    public string PermissionCode { get; set; } = string.Empty;
    public DateTimeOffset GrantedAt { get; set; }
    public Guid GrantedByEmployeeId { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? RevokedByEmployeeId { get; set; }
}

/// <summary>Dated member-specific permission grant on one committee membership (D-042). Revoked, never deleted.</summary>
public sealed class OrganizationalGroupMembershipPermissionGrant
{
    public Guid Id { get; set; }
    public Guid OrganizationalGroupMembershipId { get; set; }
    public string PermissionCode { get; set; } = string.Empty;
    public DateTimeOffset GrantedAt { get; set; }
    public Guid GrantedByEmployeeId { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? RevokedByEmployeeId { get; set; }
}

public sealed class OrganizationalGroupMembership
{
    public Guid Id { get; set; }
    public Guid OrganizationalGroupId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public Guid AssignedByEmployeeId { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class EmployeeStatusHistory
{
    private EmployeeStatusHistory()
    {
    }

    public EmployeeStatusHistory(
        Guid id,
        Guid employeeId,
        EmploymentStatus previousStatus,
        EmploymentStatus newStatus,
        string? reason,
        Guid changedByEmployeeId,
        DateTimeOffset changedAt,
        Guid operationId)
    {
        Id = id;
        EmployeeId = employeeId;
        PreviousStatus = previousStatus;
        NewStatus = newStatus;
        Reason = reason;
        ChangedByEmployeeId = RequireActor(changedByEmployeeId, nameof(changedByEmployeeId));
        ChangedAt = changedAt;
        OperationId = operationId;
    }

    public Guid Id { get; private set; }
    public Guid EmployeeId { get; private set; }
    public EmploymentStatus PreviousStatus { get; private set; }
    public EmploymentStatus NewStatus { get; private set; }
    public string? Reason { get; private set; }
    public Guid ChangedByEmployeeId { get; private set; }
    public DateTimeOffset ChangedAt { get; private set; }
    public Guid OperationId { get; private set; }

    private static Guid RequireActor(Guid actorId, string parameterName) =>
        actorId == Guid.Empty ? throw new ArgumentException("An audit actor is required.", parameterName) : actorId;
}

public sealed class EmploymentChangeSet
{
    private static readonly JsonSerializerOptions SnapshotSerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private EmploymentChangeSet()
    {
    }

    public EmploymentChangeSet(
        Guid id,
        Guid targetEmployeeId,
        string operationType,
        Guid performedByEmployeeId,
        string? reason,
        EmploymentAuditSnapshot beforeSnapshot,
        EmploymentAuditSnapshot afterSnapshot,
        Guid correlationId,
        DateTimeOffset performedAt)
    {
        Id = id;
        TargetEmployeeId = targetEmployeeId;
        OperationType = operationType;
        PerformedByEmployeeId = performedByEmployeeId == Guid.Empty
            ? throw new ArgumentException("An audit actor is required.", nameof(performedByEmployeeId))
            : performedByEmployeeId;
        Reason = reason;
        BeforeSnapshot = SerializeSnapshot(beforeSnapshot);
        AfterSnapshot = SerializeSnapshot(afterSnapshot);
        CorrelationId = correlationId;
        PerformedAt = performedAt;
    }

    public Guid Id { get; private set; }
    public Guid TargetEmployeeId { get; private set; }
    public string OperationType { get; private set; } = string.Empty;
    public Guid PerformedByEmployeeId { get; private set; }
    public string? Reason { get; private set; }
    public string BeforeSnapshot { get; private set; } = "{}";
    public string AfterSnapshot { get; private set; } = "{}";
    public Guid CorrelationId { get; private set; }
    public DateTimeOffset PerformedAt { get; private set; }

    private static string SerializeSnapshot(EmploymentAuditSnapshot snapshot) =>
        JsonSerializer.Serialize(snapshot ?? throw new ArgumentNullException(nameof(snapshot)), SnapshotSerializerOptions);
}

public sealed class EmployeeStrike
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid IssuedByEmployeeId { get; set; }
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? RemovedAt { get; set; }
    public Guid? RemovedByEmployeeId { get; set; }
    public string? RemovalReason { get; set; }
}

public sealed record EmploymentAuditSnapshot(
    int SchemaVersion = 1,
    string? EmployeeNumber = null,
    string? DisplayName = null,
    string? WorkEmail = null,
    string? Gender = null,
    string? EmploymentStatus = null,
    DateTimeOffset? HiredAt = null,
    DateTimeOffset? ActivatedAt = null,
    DateTimeOffset? DeactivatedAt = null,
    string? JobTitle = null,
    Guid? DepartmentId = null,
    IReadOnlyList<string>? RoleCodes = null,
    IReadOnlyList<Guid>? OrganizationalGroupIds = null);
