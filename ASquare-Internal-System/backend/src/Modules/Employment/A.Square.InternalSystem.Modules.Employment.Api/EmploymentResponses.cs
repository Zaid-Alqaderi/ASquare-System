using A.Square.InternalSystem.Modules.Employment.Application;
using A.Square.InternalSystem.Modules.Employment.Domain;
using A.Square.InternalSystem.Foundation.Domain;

namespace A.Square.InternalSystem.Modules.Employment.Api;

public sealed record EmploymentEmployeeResponse(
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
    EmployeeJobAssignmentResponse? CurrentJob,
    EmployeeDepartmentMembershipResponse? CurrentDepartment,
    IReadOnlyList<EmployeeJobAssignmentResponse> JobHistory,
    IReadOnlyList<EmployeeDepartmentMembershipResponse> DepartmentHistory,
    IReadOnlyList<EmployeeRoleAssignmentResponse> RoleHistory,
    IReadOnlyList<OrganizationalGroupMembershipResponse> CommitteeHistory,
    IReadOnlyList<EmployeeStatusHistoryResponse> StatusHistory,
    IReadOnlyList<EmploymentChangeSetResponse> ChangeSets);

public sealed record EmployeeJobAssignmentResponse(
    Guid Id,
    string JobTitle,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    string ChangeReason,
    Guid AssignedByEmployeeId,
    DateTimeOffset CreatedAt);

public sealed record EmployeeDepartmentMembershipResponse(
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

public sealed record EmployeeRoleAssignmentResponse(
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

public sealed record OrganizationalGroupMembershipResponse(
    Guid Id,
    Guid OrganizationalGroupId,
    string? GroupCode,
    string? GroupDisplayName,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    Guid AssignedByEmployeeId,
    string? Reason,
    DateTimeOffset CreatedAt);

public sealed record EmployeeStatusHistoryResponse(
    Guid Id,
    EmploymentStatus? PreviousStatus,
    EmploymentStatus NewStatus,
    string? Reason,
    Guid ChangedByEmployeeId,
    DateTimeOffset ChangedAt,
    Guid OperationId);

public sealed record EmploymentChangeSetResponse(
    Guid Id,
    EmploymentChangeOperationType OperationType,
    Guid PerformedByEmployeeId,
    string Reason,
    string? BeforeSnapshot,
    string? AfterSnapshot,
    Guid CorrelationId,
    DateTimeOffset PerformedAt);

public static class EmploymentResponseMapper
{
    public static EmploymentEmployeeResponse Map(EmploymentEmployeeSnapshot employee) =>
        new(
            employee.Id,
            employee.EmployeeNumber,
            employee.DisplayName,
            employee.WorkEmail,
            employee.EmploymentStatus,
            employee.HiredAt,
            employee.ActivatedAt,
            employee.DeactivatedAt,
            employee.CreatedByEmployeeId,
            employee.CreatedAt,
            employee.UpdatedAt,
            employee.RowVersion,
            employee.CurrentJob is null ? null : Map(employee.CurrentJob),
            employee.CurrentDepartment is null ? null : Map(employee.CurrentDepartment),
            employee.JobHistory.Select(Map).ToArray(),
            employee.DepartmentHistory.Select(Map).ToArray(),
            employee.RoleHistory.Select(Map).ToArray(),
            employee.CommitteeHistory.Select(Map).ToArray(),
            employee.StatusHistory.Select(Map).ToArray(),
            employee.ChangeSets.Select(Map).ToArray());

    private static EmployeeJobAssignmentResponse Map(EmployeeJobAssignmentSnapshot item) =>
        new(item.Id, item.JobTitle, item.StartedAt, item.EndedAt, item.ChangeReason, item.AssignedByEmployeeId, item.CreatedAt);

    private static EmployeeDepartmentMembershipResponse Map(EmployeeDepartmentMembershipSnapshot item) =>
        new(item.Id, item.DepartmentId, item.DepartmentCode, item.DepartmentDisplayName, item.DepartmentIsActive, item.StartedAt, item.EndedAt, item.AssignedByEmployeeId, item.ChangeReason, item.CreatedAt);

    private static EmployeeRoleAssignmentResponse Map(EmployeeRoleAssignmentSnapshot item) =>
        new(item.Id, item.RoleId, item.RoleCode, item.RoleDisplayName, item.ScopeDepartmentId, item.StartedAt, item.EndedAt, item.AssignedByEmployeeId, item.Reason, item.CreatedAt);

    private static OrganizationalGroupMembershipResponse Map(OrganizationalGroupMembershipSnapshot item) =>
        new(item.Id, item.OrganizationalGroupId, item.GroupCode, item.GroupDisplayName, item.StartedAt, item.EndedAt, item.AssignedByEmployeeId, item.Reason, item.CreatedAt);

    private static EmployeeStatusHistoryResponse Map(EmployeeStatusHistorySnapshot item) =>
        new(item.Id, item.PreviousStatus, item.NewStatus, item.Reason, item.ChangedByEmployeeId, item.ChangedAt, item.OperationId);

    private static EmploymentChangeSetResponse Map(EmploymentChangeSetSnapshot item) =>
        new(item.Id, item.OperationType, item.PerformedByEmployeeId, item.Reason, item.BeforeSnapshot, item.AfterSnapshot, item.CorrelationId, item.PerformedAt);
}
