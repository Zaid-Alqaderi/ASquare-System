using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence;

/// <summary>Read-only view of Organization's employees for Identity (D-028). It never writes employment data.</summary>
internal sealed class EmployeeDirectory(IInternalSystemDbSession dbContext) : IEmployeeDirectory
{
    public Task<EmployeeIdentityView?> GetByIdAsync(Guid employeeId, CancellationToken cancellationToken) =>
        dbContext.Set<Employee>()
            .AsNoTracking()
            .Where(employee => employee.Id == employeeId)
            .Select(ToView)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<EmployeeIdentityView?> GetByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken) =>
        dbContext.Set<Employee>()
            .AsNoTracking()
            .Where(employee => employee.NormalizedWorkEmail == normalizedEmail)
            .Select(ToView)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> HoldsActiveRoleAsync(
        Guid employeeId,
        IReadOnlyCollection<string> roleCodes,
        CancellationToken cancellationToken)
    {
        var codes = roleCodes.ToArray();
        return dbContext.Set<EmployeeRoleAssignment>()
            .AsNoTracking()
            .Where(assignment => assignment.EmployeeId == employeeId && assignment.EndedAt == null)
            .Join(
                dbContext.Set<Role>().AsNoTracking(),
                assignment => assignment.RoleId,
                role => role.Id,
                (_, role) => role.Code)
            .AnyAsync(code => codes.Contains(code), cancellationToken);
    }

    private static readonly System.Linq.Expressions.Expression<Func<Employee, EmployeeIdentityView?>> ToView =
        employee => new EmployeeIdentityView(
            employee.Id,
            employee.WorkEmail,
            employee.DisplayName,
            employee.EmploymentStatus);
}
