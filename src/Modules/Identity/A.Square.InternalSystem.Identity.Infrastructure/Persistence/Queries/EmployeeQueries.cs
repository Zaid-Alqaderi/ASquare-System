using A.Square.InternalSystem.Identity.Application.Employees.ListEmployees;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Activation;
using A.Square.InternalSystem.Identity.Domain.Employees;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Queries;

internal sealed class EmployeeQueries(IInternalSystemDbSession dbContext) : IEmployeeQueries
{
    public Task<Employee?> GetByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        dbContext.Set<Employee>().SingleOrDefaultAsync(
            employee => employee.NormalizedEmail == normalizedEmail,
            cancellationToken);

    public async Task<IReadOnlyList<EmployeeDirectoryItem>> ListDirectoryAsync(CancellationToken cancellationToken)
    {
        var employees = await dbContext.Set<Employee>()
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        var latestSent = await dbContext.Set<EmployeeActivation>()
            .AsNoTracking()
            .GroupBy(activation => activation.EmployeeId)
            .Select(group => new { EmployeeId = group.Key, SentAt = group.Max(activation => activation.CreatedAt) })
            .ToDictionaryAsync(row => row.EmployeeId, row => row.SentAt, cancellationToken);

        return employees
            .Select(employee => new EmployeeDirectoryItem(
                employee.Id,
                employee.Email,
                employee.FirstName,
                employee.LastName,
                employee.Status,
                employee.DepartmentId,
                latestSent.TryGetValue(employee.Id, out var sentAt) ? sentAt : null))
            .OrderByDescending(item => item.LastActivationSentAt.HasValue)
            .ThenByDescending(item => item.LastActivationSentAt)
            .ThenBy(item => item.LastName)
            .ThenBy(item => item.FirstName)
            .ToList();
    }
}
