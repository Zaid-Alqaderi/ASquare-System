namespace A.Square.InternalSystem.Organization.Application.Provisioning;

/// <summary>
/// Creates an Active employee with one Organization role (idempotent by <see cref="EmployeeId"/>).
/// </summary>
public sealed record EnsureActiveEmployeeRequest(
    Guid EmployeeId,
    string EmployeeNumber,
    string DisplayName,
    string WorkEmail,
    string RoleCode,
    Guid RoleAssignmentId,
    string Reason,
    Guid? RoleScopeDepartmentId = null,
    Guid? DepartmentMembershipId = null,
    Guid? DepartmentId = null,
    IReadOnlyList<AdditionalEmployeeRoleAssignment>? AdditionalRoleAssignments = null);

public sealed record AdditionalEmployeeRoleAssignment(
    string RoleCode,
    Guid RoleAssignmentId,
    Guid? ScopeDepartmentId = null);

/// <summary>Links an employee to an external identity subject (idempotent by <see cref="LinkId"/> and by subject).</summary>
public sealed record EnsureIdentityLinkRequest(
    Guid EmployeeId,
    Guid LinkId,
    string Provider,
    string SubjectId);

/// <summary>
/// Organization-owned application contract (D-028, D-034: Organization is the only writer of
/// <c>employees</c>, <c>employee_role_assignments</c> and <c>employee_identity_links</c>). Development seeders
/// in Identity and the Host call it instead of writing Organization tables themselves. Each call commits its
/// own unit of work, so the rows it creates can be referenced by foreign keys immediately afterwards.
/// </summary>
public interface IEmployeeProvisioningService
{
    Task EnsureActiveEmployeeAsync(EnsureActiveEmployeeRequest request, CancellationToken cancellationToken = default);

    Task EnsureIdentityLinkAsync(EnsureIdentityLinkRequest request, CancellationToken cancellationToken = default);
}
