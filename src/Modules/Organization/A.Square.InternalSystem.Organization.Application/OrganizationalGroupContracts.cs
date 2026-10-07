using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.Organization.Application;

/// <summary>Shared Audit codes for committee management (D-042).</summary>
public static class OrganizationAuditCodes
{
    public const string ModuleCode = "Organization";
    public const string ResourceTypeOrganizationalGroup = "OrganizationalGroup";
    public const string CommitteeCreated = "CommitteeCreated";
    public const string CommitteeUpdated = "CommitteeUpdated";
    public const string CommitteeDeactivated = "CommitteeDeactivated";
    public const string CommitteeReactivated = "CommitteeReactivated";
    public const string CommitteeDeleted = "CommitteeDeleted";
    public const string CommitteePermissionsChanged = "CommitteePermissionsChanged";
    public const string CommitteeMemberPermissionsChanged = "CommitteeMemberPermissionsChanged";

    public static readonly IReadOnlySet<string> Actions = new HashSet<string>(StringComparer.Ordinal)
    {
        CommitteeCreated,
        CommitteeUpdated,
        CommitteeDeactivated,
        CommitteeReactivated,
        CommitteeDeleted,
        CommitteePermissionsChanged,
        CommitteeMemberPermissionsChanged,
    };
}

/// <summary>
/// Organization-owned read contract for committees, their permissions and members (D-042). Callers authorize first.
/// </summary>
public interface IOrganizationalGroupQueryService
{
    Task<IReadOnlyList<PermissionDefinitionDto>> ListPermissionsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CommitteeSummaryDto>> ListAsync(CancellationToken cancellationToken = default);

    Task<CommitteeDetailDto?> GetAsync(Guid committeeId, CancellationToken cancellationToken = default);

    /// <summary>Returns the employee who holds <paramref name="membershipId"/> in <paramref name="committeeId"/>.</summary>
    Task<Guid?> FindMemberEmployeeIdAsync(
        Guid committeeId,
        Guid membershipId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the employee's active committee memberships with each committee's and member's own grants, plus the
    /// effective union. Inactive committees are listed but contribute nothing. Null when the employee does not exist.
    /// </summary>
    Task<EmployeePermissionBreakdownDto?> GetEmployeePermissionsAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Organization-owned write contract for committees and their permission grants (D-042). Only the active CEO may
/// call it successfully; membership add/remove stays on <see cref="IOrganizationalGroupMembershipCommandService"/>.
/// </summary>
public interface IOrganizationalGroupCommandService
{
    Task<CommitteeMutationResult> CreateAsync(
        CurrentEmployeeAuthorizationContext caller,
        CommitteeCreateCommand command,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<CommitteeMutationResult> UpdateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid committeeId,
        CommitteeUpdateCommand command,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<CommitteeMutationResult> SetActiveAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid committeeId,
        Guid rowVersion,
        bool isActive,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    /// <summary>Hard-deletes a non-system committee with no active members, along with its permission grants.</summary>
    Task<CommitteeMutationResult> DeleteAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid committeeId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<CommitteeMutationResult> SetPermissionsAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid committeeId,
        CommitteePermissionsCommand command,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<CommitteeMutationResult> SetMemberPermissionsAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid committeeId,
        Guid membershipId,
        CommitteePermissionsCommand command,
        Guid correlationId,
        CancellationToken cancellationToken = default);
}

public sealed record CommitteeCreateCommand(
    string DisplayName,
    string? Description,
    IReadOnlyList<string> PermissionCodes);

public sealed record CommitteeUpdateCommand(Guid RowVersion, string DisplayName, string? Description);

public sealed record CommitteePermissionsCommand(Guid RowVersion, IReadOnlyList<string> PermissionCodes);

public sealed record PermissionDefinitionDto(string Code, string Module, string DisplayName, string Description);

public sealed record CommitteeSummaryDto(
    Guid Id,
    string Code,
    string DisplayName,
    string? Description,
    bool IsActive,
    bool IsSystem,
    IReadOnlyList<string> PermissionCodes,
    int ActiveMemberCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    Guid RowVersion);

public sealed record CommitteeMemberDto(
    Guid MembershipId,
    Guid EmployeeId,
    string EmployeeNumber,
    string DisplayName,
    string EmploymentStatus,
    DateTimeOffset StartedAt,
    Guid AssignedByEmployeeId,
    string? Reason,
    IReadOnlyList<string> MemberPermissionCodes,
    IReadOnlyList<string> EffectivePermissionCodes);

public sealed record CommitteePermissionGrantHistoryDto(
    Guid Id,
    Guid? MembershipId,
    string PermissionCode,
    DateTimeOffset GrantedAt,
    Guid GrantedByEmployeeId,
    DateTimeOffset? RevokedAt,
    Guid? RevokedByEmployeeId);

public sealed record CommitteeDetailDto(
    Guid Id,
    string Code,
    string DisplayName,
    string? Description,
    bool IsActive,
    bool IsSystem,
    IReadOnlyList<string> PermissionCodes,
    IReadOnlyList<CommitteeMemberDto> Members,
    IReadOnlyList<CommitteePermissionGrantHistoryDto> PermissionHistory,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    Guid RowVersion);

public sealed record EmployeePermissionBreakdownDto(
    Guid EmployeeId,
    IReadOnlyList<string> EffectivePermissionCodes,
    IReadOnlyList<EmployeeCommitteeAccessDto> Committees);

public sealed record EmployeeCommitteeAccessDto(
    Guid CommitteeId,
    string Code,
    string DisplayName,
    bool IsActive,
    bool IsSystem,
    Guid CommitteeRowVersion,
    Guid MembershipId,
    DateTimeOffset StartedAt,
    IReadOnlyList<string> CommitteePermissionCodes,
    IReadOnlyList<string> MemberPermissionCodes);

public static class EmployeePermissionBreakdown
{
    /// <summary>D-042 union of committee and member grants across active committees; inactive ones grant nothing.</summary>
    public static IReadOnlyList<string> EffectiveCodes(IEnumerable<EmployeeCommitteeAccessDto> committees) =>
        committees
            .Where(committee => committee.IsActive)
            .SelectMany(committee => committee.CommitteePermissionCodes.Concat(committee.MemberPermissionCodes))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
}

public abstract record CommitteeMutationResult
{
    public sealed record Success(CommitteeDetailDto Committee) : CommitteeMutationResult;

    public sealed record Created(CommitteeDetailDto Committee) : CommitteeMutationResult;

    public sealed record Deleted() : CommitteeMutationResult;

    public sealed record Denied() : CommitteeMutationResult;

    public sealed record NotFound() : CommitteeMutationResult;

    public sealed record Conflict(string Detail) : CommitteeMutationResult;

    public sealed record Invalid(string Detail) : CommitteeMutationResult;

    public sealed record ValidationFailed(string Detail) : CommitteeMutationResult;
}
