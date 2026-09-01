using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Employment.Domain;

namespace A.Square.InternalSystem.Modules.Employment.Application;

public sealed record CreateEmployeeCommand(
    Guid ActorEmployeeId,
    string EmployeeNumber,
    string DisplayName,
    string WorkEmail,
    DateTimeOffset HiredAt,
    string JobTitle,
    Guid? DepartmentId,
    IReadOnlyCollection<string> InitialRoleCodes,
    string Reason,
    Guid OperationId,
    Guid CorrelationId);

public sealed record EmployeeMutationCommand(
    Guid ActorEmployeeId,
    Guid TargetEmployeeId,
    long ExpectedRowVersion,
    string Reason,
    Guid OperationId,
    Guid CorrelationId);

public sealed record PromoteEmployeeCommand(
    Guid ActorEmployeeId,
    Guid TargetEmployeeId,
    long ExpectedRowVersion,
    string JobTitle,
    string Reason,
    Guid OperationId,
    Guid CorrelationId);

public sealed record TransferEmployeeCommand(
    Guid ActorEmployeeId,
    Guid TargetEmployeeId,
    long ExpectedRowVersion,
    Guid DepartmentId,
    string Reason,
    Guid OperationId,
    Guid CorrelationId);

public sealed record AssignRoleCommand(
    Guid ActorEmployeeId,
    Guid TargetEmployeeId,
    long ExpectedRowVersion,
    string RoleCode,
    string Reason,
    Guid OperationId,
    Guid CorrelationId);

public sealed record RevokeRoleCommand(
    Guid ActorEmployeeId,
    Guid TargetEmployeeId,
    long ExpectedRowVersion,
    string RoleCode,
    string Reason,
    Guid OperationId,
    Guid CorrelationId);

public sealed record AssignCommitteeMembershipCommand(
    Guid ActorEmployeeId,
    Guid TargetEmployeeId,
    long ExpectedRowVersion,
    Guid OrganizationalGroupId,
    string Reason,
    Guid OperationId,
    Guid CorrelationId);

public sealed record RevokeCommitteeMembershipCommand(
    Guid ActorEmployeeId,
    Guid TargetEmployeeId,
    long ExpectedRowVersion,
    Guid OrganizationalGroupId,
    string Reason,
    Guid OperationId,
    Guid CorrelationId);

public sealed record HandoverCeoCommand(
    Guid ActorEmployeeId,
    long OutgoingExpectedRowVersion,
    Guid IncomingEmployeeId,
    long IncomingExpectedRowVersion,
    string Reason,
    Guid OperationId,
    Guid CorrelationId);

public sealed record EmploymentEmployeeSnapshot(
    Guid Id,
    string EmployeeNumber,
    string DisplayName,
    string WorkEmail,
    EmploymentStatus EmploymentStatus,
    DateTimeOffset HiredAt,
    DateTimeOffset? ActivatedAt,
    DateTimeOffset? DeactivatedAt,
    Guid? CreatedByEmployeeId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long RowVersion,
    EmployeeJobAssignmentSnapshot? CurrentJob,
    EmployeeDepartmentMembershipSnapshot? CurrentDepartment,
    IReadOnlyList<EmployeeJobAssignmentSnapshot> JobHistory,
    IReadOnlyList<EmployeeDepartmentMembershipSnapshot> DepartmentHistory,
    IReadOnlyList<EmployeeRoleAssignmentSnapshot> RoleHistory,
    IReadOnlyList<OrganizationalGroupMembershipSnapshot> CommitteeHistory,
    IReadOnlyList<EmployeeStatusHistorySnapshot> StatusHistory,
    IReadOnlyList<EmploymentChangeSetSnapshot> ChangeSets);

public sealed record EmployeeJobAssignmentSnapshot(
    Guid Id,
    string JobTitle,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    string ChangeReason,
    Guid AssignedByEmployeeId,
    DateTimeOffset CreatedAt);

public sealed record EmployeeDepartmentMembershipSnapshot(
    Guid Id,
    Guid DepartmentId,
    string? DepartmentCode,
    string? DepartmentDisplayName,
    bool? DepartmentIsActive,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    Guid? AssignedByEmployeeId,
    string? ChangeReason,
    DateTimeOffset CreatedAt);

public sealed record EmployeeRoleAssignmentSnapshot(
    Guid Id,
    Guid RoleId,
    string? RoleCode,
    string? RoleDisplayName,
    Guid? ScopeDepartmentId,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    Guid? AssignedByEmployeeId,
    string? Reason,
    DateTimeOffset CreatedAt);

public sealed record OrganizationalGroupMembershipSnapshot(
    Guid Id,
    Guid OrganizationalGroupId,
    string? GroupCode,
    string? GroupDisplayName,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    Guid AssignedByEmployeeId,
    string? Reason,
    DateTimeOffset CreatedAt);

public sealed record EmployeeStatusHistorySnapshot(
    Guid Id,
    EmploymentStatus? PreviousStatus,
    EmploymentStatus NewStatus,
    string? Reason,
    Guid ChangedByEmployeeId,
    DateTimeOffset ChangedAt,
    Guid OperationId);

public sealed record EmploymentChangeSetSnapshot(
    Guid Id,
    EmploymentChangeOperationType OperationType,
    Guid PerformedByEmployeeId,
    string Reason,
    string? BeforeSnapshot,
    string? AfterSnapshot,
    Guid CorrelationId,
    DateTimeOffset PerformedAt);
