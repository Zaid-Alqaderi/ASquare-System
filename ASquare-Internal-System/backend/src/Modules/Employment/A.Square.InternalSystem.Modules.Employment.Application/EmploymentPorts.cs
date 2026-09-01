using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Employment.Domain;

namespace A.Square.InternalSystem.Modules.Employment.Application;

public static class EmploymentRoleCodes
{
    public const string Employee = "Employee";
    public const string HeadOfDepartment = "HeadOfDepartment";
    public const string Administration = "Administration";
    public const string ChiefExecutiveOfficer = "CEO";
}

public sealed record EmploymentAuthorizationSnapshot(Guid EmployeeId, bool IsActive, bool IsCeo);

public interface IEmploymentAuthorization
{
    Task<EmploymentAuthorizationSnapshot?> GetAsync(Guid employeeId, CancellationToken cancellationToken);
}

public interface IEmploymentEmployeeIdentityResolver
{
    Task<Guid?> ResolveAsync(ExternalIdentitySubject subject, CancellationToken cancellationToken);
}

public interface IEmploymentRepository
{
    Task<IReadOnlyList<EmploymentEmployeeSnapshot>> ListAsync(CancellationToken cancellationToken);

    Task<EmploymentEmployeeSnapshot?> GetAsync(Guid employeeId, CancellationToken cancellationToken);

    Task<bool> HasActiveIdentityLinkAsync(Guid employeeId, CancellationToken cancellationToken);

    Task<bool> HasStatusOperationAsync(Guid employeeId, Guid operationId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<string, Role>> GetRolesByCodeAsync(
        IReadOnlyCollection<string> roleCodes,
        CancellationToken cancellationToken);

    Task<bool> IsActiveDepartmentAsync(Guid departmentId, CancellationToken cancellationToken);

    Task<bool> IsActiveOrganizationalGroupAsync(Guid organizationalGroupId, CancellationToken cancellationToken);

    Task<bool> HasActiveCommitteeMembershipAsync(
        Guid employeeId,
        Guid organizationalGroupId,
        CancellationToken cancellationToken);

    Task<bool> HasActiveCeoAsync(Guid excludingEmployeeId, CancellationToken cancellationToken);

    Task<bool> HasActiveHeadForDepartmentAsync(
        Guid departmentId,
        Guid excludingEmployeeId,
        CancellationToken cancellationToken);

    Task<int> CountActiveRoleAsync(string roleCode, CancellationToken cancellationToken);

    Task CreateAsync(
        Employee employee,
        EmployeeJobAssignment jobAssignment,
        EmployeeDepartmentMembership? departmentMembership,
        IReadOnlyCollection<EmployeeRoleAssignment> roleAssignments,
        EmploymentChangeSet changeSet,
        EmployeeStatusHistory statusHistory,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task ActivateAsync(
        Guid employeeId,
        long expectedRowVersion,
        EmployeeStatusHistory statusHistory,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task DeactivateAsync(
        Guid employeeId,
        long expectedRowVersion,
        DateTimeOffset changedAt,
        EmployeeStatusHistory statusHistory,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task PromoteAsync(
        Guid employeeId,
        long expectedRowVersion,
        EmployeeJobAssignment newJobAssignment,
        DateTimeOffset changedAt,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task TransferAsync(
        Guid employeeId,
        long expectedRowVersion,
        EmployeeDepartmentMembership newMembership,
        DateTimeOffset changedAt,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task RevokeDepartmentAsync(
        Guid employeeId,
        long expectedRowVersion,
        DateTimeOffset changedAt,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task AssignRoleAsync(
        Guid employeeId,
        long expectedRowVersion,
        EmployeeRoleAssignment roleAssignment,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task RevokeRoleAsync(
        Guid employeeId,
        long expectedRowVersion,
        Guid roleId,
        DateTimeOffset changedAt,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task AssignCommitteeMembershipAsync(
        Guid employeeId,
        long expectedRowVersion,
        OrganizationalGroupMembership membership,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task RevokeCommitteeMembershipAsync(
        Guid employeeId,
        long expectedRowVersion,
        Guid organizationalGroupId,
        DateTimeOffset changedAt,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task HandoverCeoAsync(
        Guid outgoingEmployeeId,
        long outgoingExpectedRowVersion,
        Guid incomingEmployeeId,
        long incomingExpectedRowVersion,
        Guid ceoRoleId,
        DateTimeOffset changedAt,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);
}
