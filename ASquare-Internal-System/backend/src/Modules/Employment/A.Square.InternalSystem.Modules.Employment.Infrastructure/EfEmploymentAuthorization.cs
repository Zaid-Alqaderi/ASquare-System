using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Employment.Application;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Modules.Employment.Infrastructure;

public sealed class EfEmploymentAuthorization : IEmploymentAuthorization, IEmploymentEmployeeIdentityResolver
{
    private readonly InternalSystemDbContext _dbContext;

    public EfEmploymentAuthorization(InternalSystemDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<EmploymentAuthorizationSnapshot?> GetAsync(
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

        var isCeo = await _dbContext.EmployeeRoleAssignments
            .AsNoTracking()
            .Where(assignment => assignment.EmployeeId == employeeId && assignment.EndedAt == null)
            .AnyAsync(assignment => assignment.Role.Code == EmploymentRoleCodes.ChiefExecutiveOfficer, cancellationToken);
        return new EmploymentAuthorizationSnapshot(
            employee.Id,
            employee.EmploymentStatus == EmploymentStatus.Active,
            isCeo);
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
