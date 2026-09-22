using A.Square.InternalSystem.Organization.Application;
using A.Square.InternalSystem.Organization.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseOrganizationalGroupMembershipCommandService(InternalSystemDbContext database)
    : IOrganizationalGroupMembershipCommandService
{
    private const string AdministrationCommitteeCode = "ADMINISTRATION_COMMITTEE";

    public async Task<OrganizationalGroupMembershipMutationResult> AssignAsync(
        OrganizationalGroupMembershipAssignCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!await IsAdministrationCommitteeGroupAsync(command.OrganizationalGroupId, cancellationToken))
        {
            return new OrganizationalGroupMembershipMutationResult.ValidationFailed(
                "Only the Administration Committee organizational group may be assigned through this contract.");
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

        if (!await IsAdministrationCommitteeGroupAsync(membership.OrganizationalGroupId, cancellationToken))
        {
            return new OrganizationalGroupMembershipMutationResult.ValidationFailed(
                "Only the Administration Committee organizational group may be revoked through this contract.");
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

        return new OrganizationalGroupMembershipMutationResult.Success(membership.Id);
    }

    private async Task<bool> IsAdministrationCommitteeGroupAsync(
        Guid organizationalGroupId,
        CancellationToken cancellationToken)
    {
        if (organizationalGroupId == FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId)
        {
            return true;
        }

        var group = await database.OrganizationalGroups.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == organizationalGroupId, cancellationToken);
        return group is not null
            && (string.Equals(group.Code, AdministrationCommitteeCode, StringComparison.Ordinal)
                || string.Equals(group.NormalizedCode, AdministrationCommitteeCode, StringComparison.Ordinal));
    }
}
