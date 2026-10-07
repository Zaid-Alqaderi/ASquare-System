using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Organization.Application;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.Organization.Infrastructure.Committees;

/// <summary>
/// D-042: the single writer of committees (<c>organizational_groups</c>) and their permission grant tables. Only the
/// active CEO may mutate; every successful change writes one Shared Audit event with before/after permission codes.
/// </summary>
public sealed class OrganizationalGroupCommandService(
    IInternalSystemDbSession database,
    ISharedAuditEventWriter auditWriter,
    TimeProvider timeProvider) : IOrganizationalGroupCommandService
{
    private const string CodeUniqueIndex = "ux_organizational_groups_code";
    private const int SnapshotSchemaVersion = 1;

    private static readonly JsonSerializerOptions SnapshotJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public async Task<CommitteeMutationResult> CreateAsync(
        CurrentEmployeeAuthorizationContext caller,
        CommitteeCreateCommand command,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!IsActiveCeo(caller))
        {
            return new CommitteeMutationResult.Denied();
        }

        if (!CommitteeInputValidation.TryNormalizeDisplayName(command.DisplayName, out var displayName, out var error)
            || !CommitteeInputValidation.TryNormalizeDescription(command.Description, out var description, out error)
            || !CommitteeInputValidation.TryNormalizePermissionCodes(command.PermissionCodes, out var codes, out error))
        {
            return new CommitteeMutationResult.ValidationFailed(error);
        }

        var code = await GenerateUniqueCodeAsync(displayName, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var group = new OrganizationalGroup
        {
            Id = Guid.NewGuid(),
            Code = code,
            NormalizedCode = code,
            DisplayName = displayName,
            Description = description,
            IsActive = true,
            IsSystem = false,
            CreatedAt = now,
            UpdatedAt = now,
        };
        database.Set<OrganizationalGroup>().Add(group);
        foreach (var permissionCode in codes)
        {
            database.Set<OrganizationalGroupPermissionGrant>().Add(NewGroupGrant(group.Id, permissionCode, caller, now));
        }

        await AppendAuditAsync(
            caller,
            correlationId,
            OrganizationAuditCodes.CommitteeCreated,
            group.Id,
            before: null,
            after: Snapshot(group, codes),
            now,
            cancellationToken);

        return await SaveAsync(group.Id, created: true, cancellationToken);
    }

    public Task<CommitteeMutationResult> UpdateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid committeeId,
        CommitteeUpdateCommand command,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateAsync(
            caller,
            committeeId,
            command.RowVersion,
            async (group, now) =>
            {
                if (!CommitteeInputValidation.TryNormalizeDisplayName(command.DisplayName, out var displayName, out var error)
                    || !CommitteeInputValidation.TryNormalizeDescription(command.Description, out var description, out error))
                {
                    return new CommitteeMutationResult.ValidationFailed(error);
                }

                if (group.IsSystem && !string.Equals(group.DisplayName, displayName, StringComparison.Ordinal))
                {
                    return new CommitteeMutationResult.Invalid("A system committee cannot be renamed.");
                }

                var codes = await ActiveGroupCodesAsync(group.Id, cancellationToken);
                var before = Snapshot(group, codes);
                group.DisplayName = displayName;
                group.Description = description;
                group.UpdatedAt = now;
                await AppendAuditAsync(
                    caller,
                    correlationId,
                    OrganizationAuditCodes.CommitteeUpdated,
                    group.Id,
                    before,
                    Snapshot(group, codes),
                    now,
                    cancellationToken);
                return null;
            },
            cancellationToken);

    public Task<CommitteeMutationResult> SetActiveAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid committeeId,
        Guid rowVersion,
        bool isActive,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateAsync(
            caller,
            committeeId,
            rowVersion,
            async (group, now) =>
            {
                if (group.IsSystem && !isActive)
                {
                    return new CommitteeMutationResult.Invalid("A system committee cannot be deactivated.");
                }

                if (group.IsActive == isActive)
                {
                    return new CommitteeMutationResult.Invalid(
                        isActive ? "The committee is already active." : "The committee is already inactive.");
                }

                var codes = await ActiveGroupCodesAsync(group.Id, cancellationToken);
                var before = Snapshot(group, codes);
                group.IsActive = isActive;
                group.UpdatedAt = now;
                await AppendAuditAsync(
                    caller,
                    correlationId,
                    isActive ? OrganizationAuditCodes.CommitteeReactivated : OrganizationAuditCodes.CommitteeDeactivated,
                    group.Id,
                    before,
                    Snapshot(group, codes),
                    now,
                    cancellationToken);
                return null;
            },
            cancellationToken);

    public Task<CommitteeMutationResult> SetPermissionsAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid committeeId,
        CommitteePermissionsCommand command,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateAsync(
            caller,
            committeeId,
            command.RowVersion,
            async (group, now) =>
            {
                if (!CommitteeInputValidation.TryNormalizePermissionCodes(command.PermissionCodes, out var desired, out var error))
                {
                    return new CommitteeMutationResult.ValidationFailed(error);
                }

                var activeGrants = await database.Set<OrganizationalGroupPermissionGrant>()
                    .Where(grant => grant.OrganizationalGroupId == group.Id && grant.RevokedAt == null)
                    .ToListAsync(cancellationToken);
                var beforeCodes = activeGrants.Select(grant => grant.PermissionCode).Order(StringComparer.Ordinal).ToArray();
                if (beforeCodes.SequenceEqual(desired, StringComparer.Ordinal))
                {
                    return new CommitteeMutationResult.Success(
                        (await OrganizationalGroupQueryService.LoadDetailAsync(database, group.Id, cancellationToken))!);
                }

                foreach (var grant in activeGrants.Where(grant => !desired.Contains(grant.PermissionCode, StringComparer.Ordinal)))
                {
                    Revoke(grant, caller, now);
                }

                foreach (var code in desired.Except(beforeCodes, StringComparer.Ordinal))
                {
                    database.Set<OrganizationalGroupPermissionGrant>().Add(NewGroupGrant(group.Id, code, caller, now));
                }

                group.UpdatedAt = now;
                await AppendAuditAsync(
                    caller,
                    correlationId,
                    OrganizationAuditCodes.CommitteePermissionsChanged,
                    group.Id,
                    Snapshot(group, beforeCodes),
                    Snapshot(group, desired),
                    now,
                    cancellationToken);
                return null;
            },
            cancellationToken);

    public Task<CommitteeMutationResult> SetMemberPermissionsAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid committeeId,
        Guid membershipId,
        CommitteePermissionsCommand command,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateAsync(
            caller,
            committeeId,
            command.RowVersion,
            async (group, now) =>
            {
                if (!CommitteeInputValidation.TryNormalizePermissionCodes(command.PermissionCodes, out var desired, out var error))
                {
                    return new CommitteeMutationResult.ValidationFailed(error);
                }

                var membership = await database.Set<OrganizationalGroupMembership>().AsNoTracking()
                    .SingleOrDefaultAsync(
                        candidate => candidate.Id == membershipId && candidate.OrganizationalGroupId == group.Id,
                        cancellationToken);
                if (membership is null)
                {
                    return new CommitteeMutationResult.NotFound();
                }

                if (membership.EndedAt is not null)
                {
                    return new CommitteeMutationResult.Invalid("The committee membership has ended.");
                }

                var activeGrants = await database.Set<OrganizationalGroupMembershipPermissionGrant>()
                    .Where(grant => grant.OrganizationalGroupMembershipId == membershipId && grant.RevokedAt == null)
                    .ToListAsync(cancellationToken);
                var beforeCodes = activeGrants.Select(grant => grant.PermissionCode).Order(StringComparer.Ordinal).ToArray();
                if (beforeCodes.SequenceEqual(desired, StringComparer.Ordinal))
                {
                    return new CommitteeMutationResult.Success(
                        (await OrganizationalGroupQueryService.LoadDetailAsync(database, group.Id, cancellationToken))!);
                }

                foreach (var grant in activeGrants.Where(grant => !desired.Contains(grant.PermissionCode, StringComparer.Ordinal)))
                {
                    grant.RevokedAt = now < grant.GrantedAt ? grant.GrantedAt : now;
                    grant.RevokedByEmployeeId = caller.EmployeeId;
                }

                foreach (var code in desired.Except(beforeCodes, StringComparer.Ordinal))
                {
                    database.Set<OrganizationalGroupMembershipPermissionGrant>().Add(
                        new OrganizationalGroupMembershipPermissionGrant
                        {
                            Id = Guid.NewGuid(),
                            OrganizationalGroupMembershipId = membershipId,
                            PermissionCode = code,
                            GrantedAt = now,
                            GrantedByEmployeeId = caller.EmployeeId,
                        });
                }

                group.UpdatedAt = now;
                await AppendAuditAsync(
                    caller,
                    correlationId,
                    OrganizationAuditCodes.CommitteeMemberPermissionsChanged,
                    group.Id,
                    MemberSnapshot(membership, beforeCodes),
                    MemberSnapshot(membership, desired),
                    now,
                    cancellationToken);
                return null;
            },
            cancellationToken);

    public async Task<CommitteeMutationResult> DeleteAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid committeeId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        if (!IsActiveCeo(caller))
        {
            return new CommitteeMutationResult.Denied();
        }

        var group = await database.Set<OrganizationalGroup>()
            .SingleOrDefaultAsync(candidate => candidate.Id == committeeId && candidate.DeletedAt == null, cancellationToken);
        if (group is null)
        {
            return new CommitteeMutationResult.NotFound();
        }

        if (group.RowVersion != rowVersion)
        {
            return new CommitteeMutationResult.Conflict("The committee was modified by another request.");
        }

        if (group.IsSystem)
        {
            return new CommitteeMutationResult.Invalid("A system committee cannot be deleted.");
        }

        var activeMemberCount = await database.Set<OrganizationalGroupMembership>().AsNoTracking()
            .CountAsync(
                membership => membership.OrganizationalGroupId == committeeId && membership.EndedAt == null,
                cancellationToken);
        if (activeMemberCount > 0)
        {
            return new CommitteeMutationResult.Invalid("Remove all members before deleting the committee.");
        }

        // The data model is append-only: deletion is a permanent soft-delete (never a row removal), matching every
        // other lifecycle change in this service. Existing permission/membership history rows are left untouched.
        var codes = await ActiveGroupCodesAsync(committeeId, cancellationToken);
        var before = Snapshot(group, codes);
        var now = timeProvider.GetUtcNow();
        group.IsActive = false;
        group.DeletedAt = now;
        group.DeletedByEmployeeId = caller.EmployeeId;
        group.UpdatedAt = now;
        await AppendAuditAsync(
            caller,
            correlationId,
            OrganizationAuditCodes.CommitteeDeleted,
            committeeId,
            before,
            after: new { SchemaVersion = SnapshotSchemaVersion, Deleted = true },
            now,
            cancellationToken);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            database.ChangeTracker.Clear();
            return new CommitteeMutationResult.Conflict("The committee was modified by another request.");
        }

        database.ChangeTracker.Clear();
        return new CommitteeMutationResult.Deleted();
    }

    private async Task<string> GenerateUniqueCodeAsync(string displayName, CancellationToken cancellationToken)
    {
        var codeBase = CommitteeInputValidation.BuildCodeBase(displayName);
        for (var attempt = 0; ; attempt++)
        {
            var candidate = CommitteeInputValidation.BuildCodeCandidate(codeBase, attempt);
            var exists = await database.Set<OrganizationalGroup>().AsNoTracking()
                .AnyAsync(group => group.NormalizedCode == candidate, cancellationToken);
            if (!exists)
            {
                return candidate;
            }
        }
    }

    internal static bool IsActiveCeo(CurrentEmployeeAuthorizationContext caller) =>
        string.Equals(caller.EmploymentStatus, "Active", StringComparison.Ordinal)
        && caller.Roles.Any(role =>
            role.ScopeDepartmentId is null && string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal));

    /// <param name="apply">Returns a result to short-circuit (nothing is saved) or null to save and return detail.</param>
    private async Task<CommitteeMutationResult> MutateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid committeeId,
        Guid rowVersion,
        Func<OrganizationalGroup, DateTimeOffset, Task<CommitteeMutationResult?>> apply,
        CancellationToken cancellationToken)
    {
        if (!IsActiveCeo(caller))
        {
            return new CommitteeMutationResult.Denied();
        }

        var group = await database.Set<OrganizationalGroup>()
            .SingleOrDefaultAsync(candidate => candidate.Id == committeeId && candidate.DeletedAt == null, cancellationToken);
        if (group is null)
        {
            return new CommitteeMutationResult.NotFound();
        }

        if (group.RowVersion != rowVersion)
        {
            return new CommitteeMutationResult.Conflict("The committee was modified by another request.");
        }

        var shortCircuit = await apply(group, timeProvider.GetUtcNow());
        if (shortCircuit is not null)
        {
            database.ChangeTracker.Clear();
            return shortCircuit;
        }

        return await SaveAsync(group.Id, created: false, cancellationToken);
    }

    private async Task<CommitteeMutationResult> SaveAsync(Guid committeeId, bool created, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            database.ChangeTracker.Clear();
            return new CommitteeMutationResult.Conflict("The committee was modified by another request.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres)
        {
            database.ChangeTracker.Clear();
            return new CommitteeMutationResult.Conflict(
                string.Equals(postgres.ConstraintName, CodeUniqueIndex, StringComparison.Ordinal)
                    ? "A committee with this code already exists."
                    : "The committee permissions were modified by another request.");
        }

        database.ChangeTracker.Clear();
        var detail = await OrganizationalGroupQueryService.LoadDetailAsync(database, committeeId, cancellationToken);
        if (detail is null)
        {
            return new CommitteeMutationResult.ValidationFailed("The committee could not be loaded.");
        }

        return created ? new CommitteeMutationResult.Created(detail) : new CommitteeMutationResult.Success(detail);
    }

    private async Task<string[]> ActiveGroupCodesAsync(Guid committeeId, CancellationToken cancellationToken) =>
        (await database.Set<OrganizationalGroupPermissionGrant>().AsNoTracking()
            .Where(grant => grant.OrganizationalGroupId == committeeId && grant.RevokedAt == null)
            .Select(grant => grant.PermissionCode)
            .ToListAsync(cancellationToken))
        .Order(StringComparer.Ordinal)
        .ToArray();

    private static OrganizationalGroupPermissionGrant NewGroupGrant(
        Guid committeeId,
        string permissionCode,
        CurrentEmployeeAuthorizationContext caller,
        DateTimeOffset now) =>
        new()
        {
            Id = Guid.NewGuid(),
            OrganizationalGroupId = committeeId,
            PermissionCode = permissionCode,
            GrantedAt = now,
            GrantedByEmployeeId = caller.EmployeeId,
        };

    private static void Revoke(OrganizationalGroupPermissionGrant grant, CurrentEmployeeAuthorizationContext caller, DateTimeOffset now)
    {
        grant.RevokedAt = now < grant.GrantedAt ? grant.GrantedAt : now;
        grant.RevokedByEmployeeId = caller.EmployeeId;
    }

    private static object Snapshot(OrganizationalGroup group, IReadOnlyList<string> permissionCodes) => new
    {
        SchemaVersion = SnapshotSchemaVersion,
        group.Code,
        group.DisplayName,
        group.Description,
        group.IsActive,
        PermissionCodes = permissionCodes,
    };

    private static object MemberSnapshot(OrganizationalGroupMembership membership, IReadOnlyList<string> permissionCodes) => new
    {
        SchemaVersion = SnapshotSchemaVersion,
        MembershipId = membership.Id,
        membership.EmployeeId,
        PermissionCodes = permissionCodes,
    };

    private Task AppendAuditAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid correlationId,
        string actionCode,
        Guid committeeId,
        object? before,
        object? after,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                correlationId,
                caller.EmployeeId,
                OrganizationAuditCodes.ModuleCode,
                actionCode,
                OrganizationAuditCodes.ResourceTypeOrganizationalGroup,
                committeeId,
                SharedAuditOutcomes.Succeeded,
                ToDocument(before),
                ToDocument(after),
                SnapshotSchemaVersion,
                now),
            cancellationToken);

    private static JsonDocument? ToDocument(object? snapshot) =>
        snapshot is null ? null : JsonSerializer.SerializeToDocument(snapshot, SnapshotJsonOptions);
}
