using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Files.Application;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Modules.Files.Infrastructure;

public sealed class EfEmployeeAuthorization : IEmployeeAuthorization, IEmployeeIdentityResolver
{
    private const string ChiefExecutiveOfficerRole = "CEO";
    private readonly InternalSystemDbContext _dbContext;
    private readonly FileVisibilityPolicy _policy;

    public EfEmployeeAuthorization(InternalSystemDbContext dbContext, FileVisibilityPolicy policy)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));
    }

    public async Task<EmployeeAuthorizationSnapshot?> GetAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        return await _dbContext.Employees
            .AsNoTracking()
            .Where(employee => employee.Id == employeeId)
            .Select(employee => new EmployeeAuthorizationSnapshot(
                employee.Id,
                employee.EmploymentStatus == EmploymentStatus.Active,
                _dbContext.EmployeeRoleAssignments.Any(assignment =>
                    assignment.EmployeeId == employee.Id
                    && assignment.EndedAt == null
                    && assignment.Role.Code == ChiefExecutiveOfficerRole),
                _dbContext.EmployeeDepartmentMemberships
                    .Where(membership => membership.EmployeeId == employee.Id && membership.EndedAt == null)
                    .Join(
                        _dbContext.Departments.Where(department => department.IsActive),
                        membership => membership.DepartmentId,
                        department => department.Id,
                        (_, department) => (Guid?)department.Id)
                    .FirstOrDefault(),
                _dbContext.OrganizationalGroupMemberships.Any(membership =>
                    membership.EmployeeId == employee.Id
                    && membership.EndedAt == null
                    && membership.OrganizationalGroup.IsActive
                    && membership.OrganizationalGroup.Code == _policy.AdministrationCommitteeCode)))
            .SingleOrDefaultAsync(cancellationToken);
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
                && link.SubjectId == subject.SubjectId
                && link.TenantId == subject.TenantId
                && link.UnlinkedAt == null)
            .Select(link => (Guid?)link.EmployeeId)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
