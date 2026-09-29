using System.Collections.Immutable;

namespace A.Square.InternalSystem.Application.Abstractions;

public sealed record ExternalRequestIdentity(
    bool IsAuthenticated,
    string? Provider,
    string? TenantId,
    string? SubjectId);

public sealed record ActiveRoleGrant(string RoleCode, Guid? ScopeDepartmentId);

public sealed record ActiveOrganizationalGroup(Guid GroupId, string GroupCode);

public sealed record CurrentEmployeeAuthorizationContext(
    Guid EmployeeId,
    string EmploymentStatus,
    Guid? ActiveDepartmentId,
    ImmutableArray<ActiveRoleGrant> Roles,
    ImmutableArray<ActiveOrganizationalGroup> OrganizationalGroups)
{
    /// <summary>
    /// Effective committee permission codes (D-042): active grants of the employee's active committees plus their
    /// active member-specific grants. Additive only; never used to remove access granted by roles.
    /// </summary>
    public ImmutableArray<string> Permissions { get; init; } = ImmutableArray<string>.Empty;

    public bool HasPermission(string permissionCode) =>
        string.Equals(EmploymentStatus, "Active", StringComparison.Ordinal)
        && !Permissions.IsDefaultOrEmpty
        && Permissions.Contains(permissionCode, StringComparer.Ordinal);
}

public interface IExternalRequestIdentityAccessor
{
    ValueTask<ExternalRequestIdentity> ReadAsync(CancellationToken cancellationToken = default);
}

public interface ICurrentEmployeeContextResolver
{
    Task<CurrentEmployeeAuthorizationContext?> ResolveAsync(
        ExternalRequestIdentity externalIdentity,
        CancellationToken cancellationToken = default);
}

public interface ICurrentEmployeeAccessor
{
    ValueTask<CurrentEmployeeAuthorizationContext?> GetAsync(CancellationToken cancellationToken = default);
}

public sealed record LinkEmployeeIdentityRequest(
    Guid EmployeeId,
    string Provider,
    string? TenantId,
    string SubjectId,
    DateTimeOffset LinkedAt,
    Guid? LinkedByEmployeeId);

public sealed record UnlinkEmployeeIdentityRequest(
    string Provider,
    string? TenantId,
    string SubjectId,
    DateTimeOffset UnlinkedAt);

/// <summary>
/// Authentication integration's owner-issued request contract for employee identity links.
/// Bootstrap/Authentication may request these operations; Employment Portal V1 does not expose link mutation HTTP endpoints.
/// </summary>
public interface IEmployeeIdentityLinkRequestService
{
    Task<Guid> RequestLinkAsync(LinkEmployeeIdentityRequest request, CancellationToken cancellationToken = default);

    Task<bool> RequestUnlinkAsync(UnlinkEmployeeIdentityRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Authentication-owned read contract. Answers only whether a local employee has an active identity link.
/// Does not expose provider subjects, external identifiers, or link rows.
/// </summary>
public interface IEmployeeIdentityLinkQueryService
{
    Task<bool> HasActiveIdentityLinkAsync(Guid employeeId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Identity-owned read contract (D-028). Answers only whether an employee has an active Identity credential, so
/// Employment Portal can require a usable sign-in before activating someone without depending on Identity's
/// tables. Exposes no credential state, hashes or secrets.
/// </summary>
public interface IEmployeeCredentialQueryService
{
    Task<bool> HasActiveCredentialAsync(Guid employeeId, CancellationToken cancellationToken = default);
}
