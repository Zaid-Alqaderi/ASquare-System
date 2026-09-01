using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Vendors.Application;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Modules.Vendors.Infrastructure;

public sealed class EfVendorAuthorization : IVendorAuthorization, IVendorEmployeeIdentityResolver
{
    private const string ChiefExecutiveOfficerRole = "CEO";
    private const string HeadOfDepartmentRole = "HeadOfDepartment";
    private readonly InternalSystemDbContext _dbContext;
    private readonly VendorPolicy _policy;

    public EfVendorAuthorization(InternalSystemDbContext dbContext, VendorPolicy policy)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));
    }

    public async Task<VendorAuthorizationSnapshot?> GetAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var employee = await _dbContext.Employees
            .AsNoTracking()
            .Where(item => item.Id == employeeId)
            .Select(item => new { item.Id, item.EmploymentStatus })
            .SingleOrDefaultAsync(cancellationToken);
        if (employee is null)
        {
            return null;
        }

        var roles = await _dbContext.EmployeeRoleAssignments
            .AsNoTracking()
            .Where(assignment => assignment.EmployeeId == employeeId && assignment.EndedAt == null)
            .Select(assignment => new { Code = assignment.Role.Code, assignment.ScopeDepartmentId })
            .ToListAsync(cancellationToken);
        var departments = await _dbContext.EmployeeDepartmentMemberships
            .AsNoTracking()
            .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
            .Join(
                _dbContext.Departments.AsNoTracking().Where(department => department.IsActive),
                membership => membership.DepartmentId,
                department => department.Id,
                (_, department) => new { department.Id, department.Code })
            .ToListAsync(cancellationToken);
        var eventsDepartmentIds = departments
            .Where(department => department.Code == _policy.EventsDepartmentCode)
            .Select(department => department.Id)
            .ToHashSet();
        var isCommitteeMember = await _dbContext.OrganizationalGroupMemberships
            .AsNoTracking()
            .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
            .AnyAsync(membership => membership.OrganizationalGroup.IsActive
                && membership.OrganizationalGroup.Code == _policy.AdministrationCommitteeCode, cancellationToken);

        var isCeo = roles.Any(role => role.Code == ChiefExecutiveOfficerRole);
        var isEventsEmployee = eventsDepartmentIds.Count > 0;
        var isEventsHead = roles.Any(role =>
            role.Code == HeadOfDepartmentRole
            && role.ScopeDepartmentId is not null
            && eventsDepartmentIds.Contains(role.ScopeDepartmentId.Value));
        return new VendorAuthorizationSnapshot(
            employee.Id,
            employee.EmploymentStatus == EmploymentStatus.Active,
            isCeo,
            isEventsHead,
            isEventsEmployee,
            isCommitteeMember);
    }

    public async Task<Guid?> ResolveAsync(
        ExternalIdentitySubject subject,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(subject);
        return await _dbContext.EmployeeIdentityLinks
            .AsNoTracking()
            .Where(link =>
                link.IdentityProvider == subject.IdentityProvider
                && link.TenantId == subject.TenantId
                && link.SubjectId == subject.SubjectId
                && link.UnlinkedAt == null)
            .Select(link => (Guid?)link.EmployeeId)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
