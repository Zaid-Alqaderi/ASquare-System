using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Tasks.Application;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Modules.Tasks.Infrastructure;

public sealed class EfTaskAuthorization : ITaskAuthorization, ITaskEmployeeIdentityResolver
{
    private readonly InternalSystemDbContext _dbContext;

    public EfTaskAuthorization(InternalSystemDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<TaskAuthorizationSnapshot?> GetAsync(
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

        var roleAssignments = await _dbContext.EmployeeRoleAssignments
            .AsNoTracking()
            .Where(assignment => assignment.EmployeeId == employeeId && assignment.EndedAt == null)
            .Select(assignment => new { assignment.Role.Code, assignment.ScopeDepartmentId })
            .ToListAsync(cancellationToken);
        var activeDepartmentIds = await _dbContext.EmployeeDepartmentMemberships
            .AsNoTracking()
            .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
            .Where(membership => _dbContext.Departments.Any(department =>
                department.Id == membership.DepartmentId && department.IsActive))
            .Select(membership => membership.DepartmentId)
            .ToListAsync(cancellationToken);
        var headDepartmentIds = roleAssignments
            .Where(assignment => assignment.Code == TaskRoleCodes.HeadOfDepartment
                && assignment.ScopeDepartmentId is not null
                && activeDepartmentIds.Contains(assignment.ScopeDepartmentId.Value))
            .Select(assignment => assignment.ScopeDepartmentId!.Value)
            .ToHashSet();

        return new TaskAuthorizationSnapshot(
            employee.Id,
            employee.EmploymentStatus == EmploymentStatus.Active,
            roleAssignments.Any(assignment => assignment.Code == TaskRoleCodes.ChiefExecutiveOfficer),
            roleAssignments.Any(assignment => assignment.Code == TaskRoleCodes.GlobalAdministration),
            headDepartmentIds);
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
