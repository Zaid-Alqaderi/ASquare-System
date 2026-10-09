using A.Square.InternalSystem.Organization.Application.Provisioning;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Profiles.Application;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Organization.Infrastructure;

internal sealed class EmployeeProvisioningService(
    IInternalSystemDbSession database,
    IEmployeeProfileProvisioningService profileProvisioning,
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
            var username = await EmployeeUsernamePolicy.ResolveUniqueAsync(
                request.DisplayName,
                candidate => database.Set<Employee>().AsNoTracking()
                    .AnyAsync(employee => employee.Username == candidate, cancellationToken));
            database.Set<Employee>().Add(new Employee
            {
                Id = request.EmployeeId,
                EmployeeNumber = request.EmployeeNumber,
                DisplayName = request.DisplayName,
                Username = username,
                WorkEmail = request.WorkEmail,
                EmploymentStatus = EmploymentStatus.Active,
                HiredAt = now,
                ActivatedAt = now,
                CreatedAt = now,
                UpdatedAt = now,
            });
            await database.SaveChangesAsync(cancellationToken);
        }

        // Development/identity bootstrap is still employee onboarding. Keep the same Profiles-owned invariant as
        // Employment Portal: every employee receives exactly one directory profile through the owner contract.
        await profileProvisioning.ProvisionEmptyProfileAsync(request.EmployeeId, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);

        if (request.DepartmentMembershipId.HasValue != request.DepartmentId.HasValue)
        {
            throw new ArgumentException("DepartmentMembershipId and DepartmentId must be supplied together.", nameof(request));
        }

        if (request.DepartmentMembershipId is { } membershipId && request.DepartmentId is { } departmentId
            && !await database.Set<EmployeeDepartmentMembership>().AnyAsync(
                membership => membership.Id == membershipId
                    || (membership.EmployeeId == request.EmployeeId && membership.EndedAt == null),
                cancellationToken))
        {
            database.Set<EmployeeDepartmentMembership>().Add(new EmployeeDepartmentMembership
            {
                Id = membershipId,
                EmployeeId = request.EmployeeId,
                DepartmentId = departmentId,
                StartedAt = now,
                AssignedByEmployeeId = request.EmployeeId,
                ChangeReason = request.Reason,
                CreatedAt = now,
            });
            await database.SaveChangesAsync(cancellationToken);
        }

        await EnsureRoleAssignmentAsync(
            request.EmployeeId,
            request.RoleCode,
            request.RoleAssignmentId,
            request.RoleScopeDepartmentId,
            request.Reason,
            now,
            cancellationToken);

        foreach (var additionalRole in request.AdditionalRoleAssignments ?? [])
        {
            await EnsureRoleAssignmentAsync(
                request.EmployeeId,
                additionalRole.RoleCode,
                additionalRole.RoleAssignmentId,
                additionalRole.ScopeDepartmentId,
                request.Reason,
                now,
                cancellationToken);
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

    private async Task EnsureRoleAssignmentAsync(
        Guid employeeId,
        string roleCode,
        Guid assignmentId,
        Guid? scopeDepartmentId,
        string reason,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var normalizedRole = roleCode.Trim().ToUpperInvariant();
        var role = await database.Set<Role>()
            .SingleOrDefaultAsync(candidate => candidate.NormalizedCode == normalizedRole, cancellationToken)
            ?? throw new InvalidOperationException($"Organization role '{roleCode}' does not exist.");
        if (await database.Set<EmployeeRoleAssignment>().AnyAsync(
                assignment => assignment.Id == assignmentId
                    || (assignment.EmployeeId == employeeId
                        && assignment.RoleId == role.Id
                        && assignment.ScopeDepartmentId == scopeDepartmentId
                        && assignment.EndedAt == null),
                cancellationToken))
        {
            return;
        }

        database.Set<EmployeeRoleAssignment>().Add(new EmployeeRoleAssignment
        {
            Id = assignmentId,
            EmployeeId = employeeId,
            RoleId = role.Id,
            ScopeDepartmentId = scopeDepartmentId,
            StartedAt = now,
            AssignedByEmployeeId = employeeId,
            Reason = reason,
            CreatedAt = now,
        });
        await database.SaveChangesAsync(cancellationToken);
    }
}
