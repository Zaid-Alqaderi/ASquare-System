using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Organization.Application.Provisioning;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development-only employee with a password. The employee, role and identity link are created through
/// Organization's <see cref="IEmployeeProvisioningService"/> (D-028: Identity never writes Organization tables);
/// Identity adds only the credential.
/// </summary>
public sealed class IdentityEmployeeSeeder(
    IInternalSystemDbSession dbContext,
    IEmployeeProvisioningService organization,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider)
{
    public static readonly Guid A2mbyEmployeeId = Guid.Parse("40000000-0000-0000-0000-000000000001");
    public const string A2mbyEmail = "a2mby@a-square.org";
    public const string A2mbyPassword = "12345678";

    private static readonly Guid A2mbyRoleAssignmentId = Guid.Parse("46000000-0000-0000-0000-000000000001");
    private static readonly Guid A2mbyIdentityLinkId = Guid.Parse("45000000-0000-0000-0000-000000000001");
    private static readonly Guid A2mbyDepartmentMembershipId = Guid.Parse("48000000-0000-0000-0000-000000000001");

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await organization.EnsureActiveEmployeeAsync(
            new EnsureActiveEmployeeRequest(
                A2mbyEmployeeId,
                "DEV-A2MBY",
                "A2mby Square",
                A2mbyEmail,
                RoleCodes.Employee,
                A2mbyRoleAssignmentId,
                "Development seed",
                DepartmentMembershipId: A2mbyDepartmentMembershipId,
                DepartmentId: WellKnownDepartmentIds.ItSolutions),
            cancellationToken);
        await organization.EnsureIdentityLinkAsync(
            new EnsureIdentityLinkRequest(
                A2mbyEmployeeId,
                A2mbyIdentityLinkId,
                HumanAccess.TemporaryProvider,
                A2mbyEmployeeId.ToString()),
            cancellationToken);

        if (await dbContext.Set<EmployeeCredential>().AnyAsync(
                credential => credential.EmployeeId == A2mbyEmployeeId,
                cancellationToken))
        {
            return;
        }

        dbContext.Set<EmployeeCredential>().Add(
            IdentityEmployeeFactory.CreateCredential(
                A2mbyEmployeeId,
                passwordHasher.Hash(A2mbyPassword),
                timeProvider.GetUtcNow()));
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
