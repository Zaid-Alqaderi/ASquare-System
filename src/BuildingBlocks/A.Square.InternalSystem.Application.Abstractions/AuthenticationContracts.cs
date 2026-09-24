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
    ImmutableArray<ActiveOrganizationalGroup> OrganizationalGroups);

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

/// <summary>
/// Resolves the active employee behind the current authenticated request, or null when the request
/// is anonymous or does not map to an active employee.
/// </summary>
public interface ICurrentEmployeeAccessor
{
    Task<CurrentEmployeeAuthorizationContext?> GetAsync(CancellationToken cancellationToken = default);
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
/// Employment may request these operations during onboarding but receives no table-write capability.
/// </summary>
public interface IEmployeeIdentityLinkRequestService
{
    Task<Guid> RequestLinkAsync(LinkEmployeeIdentityRequest request, CancellationToken cancellationToken = default);

    Task<bool> RequestUnlinkAsync(UnlinkEmployeeIdentityRequest request, CancellationToken cancellationToken = default);
}
