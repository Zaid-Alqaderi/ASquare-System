using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Infrastructure.EmploymentPortal;
using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.EmploymentPortal.Domain;
using A.Square.InternalSystem.Organization.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseEmploymentPortalQueryService(
    InternalSystemDbContext database,
    IEmployeeCredentialQueryService identityCredentials) : IEmploymentPortalQueryService
{
    public async Task<EmploymentPortalListResult?> ListAsync(
        CurrentEmployeeAuthorizationContext caller,
        EmploymentPortalListQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!EmploymentPortalAuthorization.CanView(caller))
        {
            return null;
        }

        var employees = database.Employees.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!Enum.TryParse<EmploymentStatus>(query.Status, ignoreCase: false, out var status))
            {
                return new EmploymentPortalListResult([], query.Page, query.PageSize, 0);
            }

            employees = employees.Where(employee => employee.EmploymentStatus == status);
        }

        if (query.DepartmentId is Guid departmentId)
        {
            var memberIds = database.EmployeeDepartmentMemberships.AsNoTracking()
                .Where(membership => membership.DepartmentId == departmentId && membership.EndedAt == null)
                .Select(membership => membership.EmployeeId);
            employees = employees.Where(employee => memberIds.Contains(employee.Id));
        }

        if (!string.IsNullOrWhiteSpace(query.RoleCode))
        {
            var roleCode = EmploymentPortalFieldNormalization.CanonicalizeRoleCode(query.RoleCode);
            var roleIds = database.Roles.AsNoTracking()
                .Where(role => role.Code == roleCode)
                .Select(role => role.Id);
            var assigneeIds = database.EmployeeRoleAssignments.AsNoTracking()
                .Where(assignment => roleIds.Contains(assignment.RoleId) && assignment.EndedAt == null)
                .Select(assignment => assignment.EmployeeId);
            employees = employees.Where(employee => assigneeIds.Contains(employee.Id));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = EmploymentPortalFieldNormalization.TrimCanonicalEdges(query.Search);
            var searchKey = search.ToUpperInvariant();
            employees = employees.Where(employee =>
                employee.EmployeeNumber.ToUpper().Contains(searchKey)
                || employee.DisplayName.ToUpper().Contains(searchKey)
                || employee.NormalizedWorkEmail.Contains(searchKey));
        }

        var totalCount = await employees.CountAsync(cancellationToken);
        var pageItems = await employees
            .OrderBy(employee => employee.EmployeeNumber)
            .ThenBy(employee => employee.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var employeeIds = pageItems.Select(employee => employee.Id).ToArray();
        var jobs = await database.EmployeeJobAssignments.AsNoTracking()
            .Where(job => employeeIds.Contains(job.EmployeeId) && job.EndedAt == null)
            .ToDictionaryAsync(job => job.EmployeeId, cancellationToken);
        var departments = await (
            from membership in database.EmployeeDepartmentMemberships.AsNoTracking()
            join department in database.Departments.AsNoTracking() on membership.DepartmentId equals department.Id
            where employeeIds.Contains(membership.EmployeeId) && membership.EndedAt == null
            select new { membership.EmployeeId, membership.DepartmentId, department.Code })
            .ToDictionaryAsync(item => item.EmployeeId, cancellationToken);
        var roles = await (
            from assignment in database.EmployeeRoleAssignments.AsNoTracking()
            join role in database.Roles.AsNoTracking() on assignment.RoleId equals role.Id
            where employeeIds.Contains(assignment.EmployeeId) && assignment.EndedAt == null
            select new { assignment.EmployeeId, role.Code })
            .ToListAsync(cancellationToken);
        var rolesByEmployee = roles
            .GroupBy(item => item.EmployeeId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group.Select(item => item.Code).OrderBy(code => code, StringComparer.Ordinal).ToArray());

        var items = pageItems.Select(employee =>
        {
            departments.TryGetValue(employee.Id, out var department);
            jobs.TryGetValue(employee.Id, out var job);
            rolesByEmployee.TryGetValue(employee.Id, out var roleCodes);
            return new EmploymentPortalListItem(
                employee.Id,
                employee.EmployeeNumber,
                employee.DisplayName,
                employee.WorkEmail,
                employee.Gender?.ToString() ?? string.Empty,
                employee.EmploymentStatus.ToString(),
                job?.JobTitle,
                department?.DepartmentId,
                department?.Code,
                roleCodes ?? Array.Empty<string>(),
                employee.RowVersion);
        }).ToArray();

        return new EmploymentPortalListResult(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<EmploymentPortalGetResult> GetByIdAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        if (!EmploymentPortalAuthorization.CanView(caller))
        {
            return new EmploymentPortalGetResult.Denied();
        }

        var detail = await EmploymentPortalMapping.LoadDetailAsync(
            database,
            identityCredentials,
            employeeId,
            cancellationToken);
        return detail is null
            ? new EmploymentPortalGetResult.NotFound()
            : new EmploymentPortalGetResult.Success(detail);
    }
}
