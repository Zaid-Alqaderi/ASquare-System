using A.Square.InternalSystem.Organization.Application.Provisioning;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Organization.Infrastructure;

internal sealed class EmployeeProvisioningService(
    IInternalSystemDbSession database,
    TimeProvider timeProvider) : IEmployeeProvisioningService
{
    public async Task EnsureActiveEmployeeAsync(
        EnsureActiveEmployeeRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.RoleCode);
        var now = timeProvider.GetUtcNow();

        if (!await database.Set<Employee>().AnyAsync(employee => employee.Id == request.EmployeeId, cancellationToken))
        {
            database.Set<Employee>().Add(new Employee
            {
                Id = request.EmployeeId,
                EmployeeNumber = request.EmployeeNumber,
                DisplayName = request.DisplayName,
                WorkEmail = request.WorkEmail,
                EmploymentStatus = EmploymentStatus.Active,
                HiredAt = now,
                ActivatedAt = now,
                CreatedAt = now,
                UpdatedAt = now,
            });
            await database.SaveChangesAsync(cancellationToken);
        }

        var normalizedRole = request.RoleCode.Trim().ToUpperInvariant();
        var role = await database.Set<Role>()
            .SingleOrDefaultAsync(candidate => candidate.NormalizedCode == normalizedRole, cancellationToken)
            ?? throw new InvalidOperationException($"Organization role '{request.RoleCode}' does not exist.");
        if (!await database.Set<EmployeeRoleAssignment>().AnyAsync(
                assignment => assignment.Id == request.RoleAssignmentId
                    || (assignment.EmployeeId == request.EmployeeId
                        && assignment.RoleId == role.Id
                        && assignment.EndedAt == null),
                cancellationToken))
        {
            database.Set<EmployeeRoleAssignment>().Add(new EmployeeRoleAssignment
            {
                Id = request.RoleAssignmentId,
                EmployeeId = request.EmployeeId,
                RoleId = role.Id,
                ScopeDepartmentId = null,
                StartedAt = now,
                AssignedByEmployeeId = request.EmployeeId,
                Reason = request.Reason,
                CreatedAt = now,
            });
            await database.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task EnsureIdentityLinkAsync(
        EnsureIdentityLinkRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.SubjectId);

        if (await database.Set<EmployeeIdentityLink>().AnyAsync(
                link => link.Id == request.LinkId
                    || (link.UnlinkedAt == null
                        && link.IdentityProvider == request.Provider
                        && link.TenantId == null
                        && link.SubjectId == request.SubjectId),
                cancellationToken))
        {
            return;
        }

        database.Set<EmployeeIdentityLink>().Add(new EmployeeIdentityLink
        {
            Id = request.LinkId,
            EmployeeId = request.EmployeeId,
            IdentityProvider = request.Provider,
            TenantId = null,
            SubjectId = request.SubjectId,
            LinkedAt = timeProvider.GetUtcNow(),
        });
        await database.SaveChangesAsync(cancellationToken);
    }
}
