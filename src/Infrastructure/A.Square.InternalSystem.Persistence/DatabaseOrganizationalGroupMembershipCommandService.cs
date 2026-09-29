using A.Square.InternalSystem.Organization.Application;
using A.Square.InternalSystem.Organization.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseOrganizationalGroupMembershipCommandService(InternalSystemDbContext database)
    : IOrganizationalGroupMembershipCommandService
{
    public async Task<OrganizationalGroupMembershipMutationResult> AssignAsync(
        OrganizationalGroupMembershipAssignCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        // D-042: any active committee may be assigned; inactive or unknown committees are rejected.
        var groupIsActive = await database.OrganizationalGroups.AsNoTracking()
            .Where(group => group.Id == command.OrganizationalGroupId)
            .Select(group => (bool?)group.IsActive)
            .SingleOrDefaultAsync(cancellationToken);
        if (groupIsActive is null)
        {
            return new OrganizationalGroupMembershipMutationResult.ValidationFailed("The committee does not exist.");
        }

        if (groupIsActive is false)
        {
            return new OrganizationalGroupMembershipMutationResult.ValidationFailed("The committee is inactive.");
        }

        var existingActive = await database.OrganizationalGroupMemberships
            .SingleOrDefaultAsync(
                membership =>
                    membership.EmployeeId == command.TargetEmployeeId
                    && membership.OrganizationalGroupId == command.OrganizationalGroupId
                    && membership.EndedAt == null,
                cancellationToken);
        if (existingActive is not null)
        {
            return new OrganizationalGroupMembershipMutationResult.AlreadyActive(existingActive.Id);
        }

        var employeeExists = await database.Employees.AsNoTracking()
            .AnyAsync(employee => employee.Id == command.TargetEmployeeId, cancellationToken);
        if (!employeeExists)
        {
            return new OrganizationalGroupMembershipMutationResult.NotFound();
        }

        var membershipId = Guid.NewGuid();
        database.OrganizationalGroupMemberships.Add(new OrganizationalGroupMembership
        {
            Id = membershipId,
            OrganizationalGroupId = command.OrganizationalGroupId,
            EmployeeId = command.TargetEmployeeId,
            StartedAt = command.StartedAt,
            EndedAt = null,
            AssignedByEmployeeId = command.ActorEmployeeId,
            Reason = command.Reason,
            CreatedAt = command.StartedAt,
        });

        return new OrganizationalGroupMembershipMutationResult.Success(membershipId);
    }

    public async Task<OrganizationalGroupMembershipMutationResult> RevokeAsync(
        OrganizationalGroupMembershipRevokeCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var membership = await database.OrganizationalGroupMemberships
            .SingleOrDefaultAsync(
                candidate =>
                    candidate.Id == command.MembershipId
                    && candidate.EmployeeId == command.TargetEmployeeId,
                cancellationToken);
        if (membership is null)
        {
            return new OrganizationalGroupMembershipMutationResult.NotFound();
        }

        if (membership.EndedAt is not null)
        {
            return new OrganizationalGroupMembershipMutationResult.AlreadyEnded(membership.Id);
        }

        // Future-effective active bootstrap memberships must end at >= started_at.
        membership.EndedAt = command.EndedAt >= membership.StartedAt
            ? command.EndedAt
            : membership.StartedAt;
        if (!string.IsNullOrWhiteSpace(command.Reason))
        {
            membership.Reason = command.Reason;
        }

        // D-042: member-specific grants end with the membership; rows are kept as history.
        var memberGrants = await database.OrganizationalGroupMembershipPermissionGrants
            .Where(grant => grant.OrganizationalGroupMembershipId == membership.Id && grant.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var grant in memberGrants)
        {
            grant.RevokedAt = membership.EndedAt < grant.GrantedAt ? grant.GrantedAt : membership.EndedAt;
            grant.RevokedByEmployeeId = command.ActorEmployeeId;
        }

        return new OrganizationalGroupMembershipMutationResult.Success(membership.Id);
    }
}
