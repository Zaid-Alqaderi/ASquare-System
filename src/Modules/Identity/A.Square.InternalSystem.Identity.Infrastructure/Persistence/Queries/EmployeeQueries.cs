using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Queries;

internal sealed class EmployeeQueries(InternalSystemDbContext dbContext) : IEmployeeQueries
{
    public Task<Employee?> GetByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        dbContext.Set<Employee>().SingleOrDefaultAsync(
            employee => employee.NormalizedEmail == normalizedEmail,
            cancellationToken);

    private static string Normalize(string value) => value.Trim().ToUpperInvariant();
    private static string NormalizeEmail(string email) => Normalize(email.Split('@')[0]) + "@" + Normalize(email.Split('@')[1]);

}
