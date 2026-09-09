using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.Profiles.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseEmployeeProfileProvisioningService(InternalSystemDbContext database)
    : IEmployeeProfileProvisioningService
{
    public async Task ProvisionEmptyProfileAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        if (employeeId == Guid.Empty)
        {
            throw new ArgumentException("An employee id is required.", nameof(employeeId));
        }

        var exists = await database.EmployeeProfiles
            .AnyAsync(profile => profile.EmployeeId == employeeId, cancellationToken);
        if (exists)
        {
            throw new InvalidOperationException(
                $"An employee profile already exists for employee '{employeeId}'.");
        }

        var now = DateTimeOffset.UtcNow;
        database.EmployeeProfiles.Add(new EmployeeProfile(
            employeeId,
            now,
            now,
            Guid.NewGuid()));
    }
}
