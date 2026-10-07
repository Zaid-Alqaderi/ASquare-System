using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.EmploymentPortal.Domain;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.EmploymentPortal.Application;

public static class EmploymentPortalAuditCodes
{
    public const string ModuleCode = "EmploymentPortal";
    public const string ResourceTypeEmployee = "Employee";
    public const string ResourceTypePortal = "EmploymentPortal";
    public const string EmploymentPortalAccessDenied = "EmploymentPortalAccessDenied";
}

public static class EmploymentPortalAuthorization
{
    public static bool IsActiveCeo(CurrentEmployeeAuthorizationContext caller) =>
        string.Equals(caller.EmploymentStatus, "Active", StringComparison.Ordinal)
        && caller.Roles.Any(role =>
            role.ScopeDepartmentId is null
            && string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal));

    /// <summary>Read-only list/detail access (D-042): active CEO, or an <c>Employees.View</c> permission holder.</summary>
    public static bool CanView(CurrentEmployeeAuthorizationContext caller) =>
        IsActiveCeo(caller) || caller.HasPermission(PermissionCodes.Employees.View);
}

public interface IEmploymentPortalQueryService
{
    Task<EmploymentPortalListResult?> ListAsync(
        CurrentEmployeeAuthorizationContext caller,
        EmploymentPortalListQuery query,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalGetResult> GetByIdAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        CancellationToken cancellationToken = default);
}

public interface IEmploymentPortalCommandService
{
    Task<EmploymentPortalMutationResult> CreateAsync(
        CurrentEmployeeAuthorizationContext caller,
        EmploymentPortalCreateDocument document,
        Guid correlationId,
        Guid operationId,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalMutationResult> PatchAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalPatchDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalMutationResult> ActivateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        Guid operationId,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalMutationResult> DeactivateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        Guid operationId,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalMutationResult> ReactivateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalReactivateDocument document,
        Guid correlationId,
        Guid operationId,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalMutationResult> PromoteAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalPromoteDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalMutationResult> TransferAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalTransferDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalMutationResult> RevokeDepartmentAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalMutationResult> AssignRoleAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalAssignRoleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalMutationResult> RevokeRoleAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        string roleCode,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalMutationResult> AssignCommitteeMembershipAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalCommitteeAssignDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalMutationResult> RevokeCommitteeMembershipAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        Guid membershipId,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalMutationResult> HandoverCeoAsync(
        CurrentEmployeeAuthorizationContext caller,
        EmploymentPortalCeoHandoverDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalMutationResult> AddStrikeAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<EmploymentPortalMutationResult> RemoveStrikeAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        Guid strikeId,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task AppendAccessDeniedAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid? resourceEmployeeId,
        CancellationToken cancellationToken = default);
}

public sealed record EmploymentPortalListQuery(
    int Page,
    int PageSize,
    string? Status,
    Guid? DepartmentId,
    string? RoleCode,
    string? Search);

public sealed record EmploymentPortalListResult(
    IReadOnlyList<EmploymentPortalListItem> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record EmploymentPortalListItem(
    Guid Id,
    string EmployeeNumber,
    string DisplayName,
    string WorkEmail,
    string Gender,
    string EmploymentStatus,
    string? CurrentJobTitle,
    Guid? CurrentDepartmentId,
    string? CurrentDepartmentCode,
    IReadOnlyList<string> ActiveRoleCodes,
    Guid RowVersion);

public sealed record EmploymentPortalDetail(
    Guid Id,
    string EmployeeNumber,
    string DisplayName,
    string WorkEmail,
    string Gender,
    string EmploymentStatus,
    DateTimeOffset HiredAt,
    DateTimeOffset? ActivatedAt,
    DateTimeOffset? DeactivatedAt,
    Guid? CreatedByEmployeeId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    Guid RowVersion,
    bool HasActiveIdentityCredential,
    EmploymentPortalJobAssignmentDto? CurrentJob,
    EmploymentPortalDepartmentMembershipDto? CurrentDepartment,
    IReadOnlyList<EmploymentPortalJobAssignmentDto> JobHistory,
    IReadOnlyList<EmploymentPortalDepartmentMembershipDto> DepartmentHistory,
    IReadOnlyList<EmploymentPortalRoleAssignmentDto> RoleHistory,
    IReadOnlyList<EmploymentPortalCommitteeMembershipDto> CommitteeHistory,
    IReadOnlyList<EmploymentPortalStatusHistoryDto> StatusHistory,
    IReadOnlyList<EmploymentPortalChangeSetDto> ChangeSets,
    IReadOnlyList<EmploymentPortalStrikeDto> Strikes);

public sealed record EmploymentPortalJobAssignmentDto(
    Guid Id,
    string JobTitle,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    string ChangeReason,
    Guid AssignedByEmployeeId,
    DateTimeOffset CreatedAt);

public sealed record EmploymentPortalDepartmentMembershipDto(
    Guid Id,
    Guid DepartmentId,
    string? DepartmentCode,
    string? DepartmentDisplayName,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    Guid AssignedByEmployeeId,
    string? ChangeReason,
    DateTimeOffset CreatedAt);

public sealed record EmploymentPortalRoleAssignmentDto(
    Guid Id,
    Guid RoleId,
    string RoleCode,
    string? RoleDisplayName,
    Guid? ScopeDepartmentId,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    Guid AssignedByEmployeeId,
    string? Reason,
    DateTimeOffset CreatedAt);

public sealed record EmploymentPortalCommitteeMembershipDto(
    Guid Id,
    Guid OrganizationalGroupId,
    string? GroupCode,
    string? GroupDisplayName,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    Guid AssignedByEmployeeId,
    string? Reason,
    DateTimeOffset CreatedAt);

public sealed record EmploymentPortalStatusHistoryDto(
    Guid Id,
    string PreviousStatus,
    string NewStatus,
    string? Reason,
    Guid ChangedByEmployeeId,
    DateTimeOffset ChangedAt,
    Guid OperationId);

public sealed record EmploymentPortalChangeSetDto(
    Guid Id,
    string OperationType,
    Guid PerformedByEmployeeId,
    string? Reason,
    string BeforeSnapshot,
    string AfterSnapshot,
    Guid CorrelationId,
    DateTimeOffset PerformedAt);

public sealed record EmploymentPortalStrikeDto(
    Guid Id,
    string Reason,
    Guid IssuedByEmployeeId,
    DateTimeOffset IssuedAt);

public sealed record EmploymentPortalRoleAssignmentInput(string RoleCode, Guid? ScopeDepartmentId);

public sealed record EmploymentPortalCreateDocument(
    string DisplayName,
    string WorkEmail,
    string Gender,
    DateTimeOffset HiredAt,
    string JobTitle,
    Guid? DepartmentId,
    IReadOnlyList<EmploymentPortalRoleAssignmentInput> InitialRoleAssignments,
    string Reason);

public sealed record EmploymentPortalPatchDocument(
    Guid RowVersion,
    string? DisplayName,
    string? WorkEmail,
    string Reason);

public sealed record EmploymentPortalLifecycleDocument(Guid RowVersion, string Reason);

public sealed record EmploymentPortalReactivateDocument(
    Guid RowVersion,
    string JobTitle,
    Guid? DepartmentId,
    IReadOnlyList<EmploymentPortalRoleAssignmentInput> RoleAssignments,
    string Reason);

public sealed record EmploymentPortalPromoteDocument(Guid RowVersion, string JobTitle, string Reason);

public sealed record EmploymentPortalTransferDocument(Guid RowVersion, Guid DepartmentId, string Reason);

public sealed record EmploymentPortalAssignRoleDocument(
    Guid RowVersion,
    string RoleCode,
    Guid? ScopeDepartmentId,
    Guid? DepartmentId,
    string Reason);

public sealed record EmploymentPortalCommitteeAssignDocument(
    Guid RowVersion,
    Guid OrganizationalGroupId,
    string Reason);

public sealed record EmploymentPortalCeoHandoverDocument(
    Guid IncomingEmployeeId,
    Guid OutgoingRowVersion,
    Guid IncomingRowVersion,
    string OutgoingJobTitle,
    Guid? OutgoingDepartmentId,
    IReadOnlyList<EmploymentPortalRoleAssignmentInput> OutgoingRoleAssignments,
    string Reason);

public abstract record EmploymentPortalGetResult
{
    public sealed record Success(EmploymentPortalDetail Employee) : EmploymentPortalGetResult;

    public sealed record NotFound() : EmploymentPortalGetResult;

    public sealed record Denied() : EmploymentPortalGetResult;
}

public abstract record EmploymentPortalMutationResult
{
    public sealed record Success(EmploymentPortalDetail Employee) : EmploymentPortalMutationResult;

    public sealed record Created(EmploymentPortalDetail Employee) : EmploymentPortalMutationResult;

    public sealed record Denied() : EmploymentPortalMutationResult;

    public sealed record NotFound() : EmploymentPortalMutationResult;

    public sealed record Conflict(string Detail) : EmploymentPortalMutationResult;

    public sealed record Invalid(string Detail) : EmploymentPortalMutationResult;

    public sealed record ValidationFailed(string Detail) : EmploymentPortalMutationResult;
}
