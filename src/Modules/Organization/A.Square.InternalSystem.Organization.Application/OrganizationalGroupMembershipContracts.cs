namespace A.Square.InternalSystem.Organization.Application;

/// <summary>
/// Organization-owned application contract for committee (organizational group) membership mutations. Any active
/// committee may be assigned (D-042). Employment Portal may invoke this contract but must not write
/// organizational-group tables directly.
/// </summary>
public interface IOrganizationalGroupMembershipCommandService
{
    Task<OrganizationalGroupMembershipMutationResult> AssignAsync(
        OrganizationalGroupMembershipAssignCommand command,
        CancellationToken cancellationToken = default);

    Task<OrganizationalGroupMembershipMutationResult> RevokeAsync(
        OrganizationalGroupMembershipRevokeCommand command,
        CancellationToken cancellationToken = default);
}

public sealed record OrganizationalGroupMembershipAssignCommand(
    Guid ActorEmployeeId,
    Guid TargetEmployeeId,
    Guid OrganizationalGroupId,
    string? Reason,
    DateTimeOffset StartedAt);

public sealed record OrganizationalGroupMembershipRevokeCommand(
    Guid ActorEmployeeId,
    Guid TargetEmployeeId,
    Guid MembershipId,
    string? Reason,
    DateTimeOffset EndedAt);

public abstract record OrganizationalGroupMembershipMutationResult
{
    public sealed record Success(Guid MembershipId) : OrganizationalGroupMembershipMutationResult;

    public sealed record AlreadyActive(Guid MembershipId) : OrganizationalGroupMembershipMutationResult;

    public sealed record AlreadyEnded(Guid MembershipId) : OrganizationalGroupMembershipMutationResult;

    public sealed record NotFound() : OrganizationalGroupMembershipMutationResult;

    public sealed record ValidationFailed(string Detail) : OrganizationalGroupMembershipMutationResult;
}
