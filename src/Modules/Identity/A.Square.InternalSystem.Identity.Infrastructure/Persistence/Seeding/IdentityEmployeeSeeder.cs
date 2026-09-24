using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Employees;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

public sealed class IdentityEmployeeSeeder(
    IInternalSystemDbSession dbContext,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider)
{
    public static readonly Guid A2mbyEmployeeId = Guid.Parse("40000000-0000-0000-0000-000000000001");
    public const string A2mbyEmail = "a2mby@a-square.org";
    public const string A2mbyPassword = "12345678";

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var normalizedEmail = IdentityEmail.Normalize(A2mbyEmail);
        if (await dbContext.Set<Employee>().AnyAsync(
                employee => employee.NormalizedEmail == normalizedEmail,
                cancellationToken))
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var employee = IdentityEmployeeFactory.CreateActive(
            A2mbyEmail,
            "A2mby",
            "Square",
            now,
            A2mbyEmployeeId);
        var credential = IdentityEmployeeFactory.CreateCredential(
            employee.Id,
            passwordHasher.Hash(A2mbyPassword),
            now);

        dbContext.Set<Employee>().Add(employee);
        dbContext.Set<EmployeeCredential>().Add(credential);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
