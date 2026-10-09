using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseFilesRepositoryExternalLinkCommandService(
    InternalSystemDbContext database,
    ISharedAuditEventWriter auditWriter,
    TimeProvider timeProvider) : IFilesRepositoryExternalLinkCommandService
{
    public async Task<FilesRepositoryExternalLinkPreAuthResult> EvaluateMutationAccessAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid linkId,
        FilesRepositoryExternalLinkMutationKind kind,
        CancellationToken cancellationToken = default)
    {
        _ = kind;
        var link = await database.RepositoryExternalLinks
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == linkId, cancellationToken);
        if (link is null || !FilesRepositoryAuthorization.IsVisibleForLinkMutationPreCheck(caller, link))
        {
            return new FilesRepositoryExternalLinkPreAuthResult.NotFound();
        }

        if (!FilesRepositoryAuthorization.CanManage(caller, link.OwnerEmployeeId))
        {
            if (link.IsArchived)
            {
                return new FilesRepositoryExternalLinkPreAuthResult.NotFound();
            }

            await AppendManageDeniedAsync(caller.EmployeeId, linkId, cancellationToken);
            return new FilesRepositoryExternalLinkPreAuthResult.Denied();
        }

        return new FilesRepositoryExternalLinkPreAuthResult.Authorized();
    }

    public async Task<FilesRepositoryExternalLinkCreateResult> CreateAsync(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryExternalLinkCreateDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        _ = correlationId;
        if (!FilesRepositoryAuthorization.IsActiveEmployee(caller))
        {
            return new FilesRepositoryExternalLinkCreateResult.Denied();
        }

        if (!FilesRepositoryExternalLinkValidator.TryNormalizeDisplayName(document.DisplayName, out var displayName, out var displayError) ||
            displayName is null)
        {
            return new FilesRepositoryExternalLinkCreateResult.ValidationFailed(displayError ?? "displayName is invalid.");
        }

        if (!FilesRepositoryExternalLinkValidator.TryNormalizeUrl(document.Url, out var url, out var urlError) ||
            url is null)
        {
            return new FilesRepositoryExternalLinkCreateResult.ValidationFailed(urlError ?? "url is invalid.");
        }

        if (!FilesRepositoryExternalLinkValidator.TryNormalizeDescription(document.Description, out var description, out var descriptionError))
        {
            return new FilesRepositoryExternalLinkCreateResult.ValidationFailed(descriptionError ?? "description is invalid.");
        }

        if (document.VisibilityChannel == RepositoryFileVisibilityChannel.Department)
        {
            if (document.VisibilityDepartmentId is not Guid departmentId || departmentId == Guid.Empty)
            {
                return new FilesRepositoryExternalLinkCreateResult.ValidationFailed(
                    "departmentId is required for the Department channel.");
            }

            var departmentExists = await database.Departments.AsNoTracking()
                .AnyAsync(department => department.Id == departmentId, cancellationToken);
            if (!departmentExists)
            {
                return new FilesRepositoryExternalLinkCreateResult.ValidationFailed("departmentId does not exist.");
            }
        }
        else if (document.VisibilityDepartmentId is not null)
        {
            return new FilesRepositoryExternalLinkCreateResult.ValidationFailed(
                "departmentId must not be supplied unless the visibility channel is Department.");
        }

        if (!FilesRepositoryAuthorization.CanAccessChannel(caller, document.VisibilityChannel, document.VisibilityDepartmentId))
        {
            return new FilesRepositoryExternalLinkCreateResult.Denied();
        }

        var now = timeProvider.GetUtcNow();
        var link = new RepositoryExternalLink(
            Guid.NewGuid(),
            displayName,
            url,
            description,
            caller.EmployeeId,
            now,
            Guid.NewGuid(),
            document.Kind,
            document.VisibilityChannel,
            document.VisibilityDepartmentId);
        database.RepositoryExternalLinks.Add(link);

        var after = FilesRepositoryAuditSnapshots.BuildSafeExternalLinkSnapshot(link);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    caller.EmployeeId,
                    FilesRepositoryAuditCodes.ModuleCode,
                    FilesRepositoryAuditCodes.ExternalLinkCreated,
                    FilesRepositoryAuditCodes.ResourceTypeLink,
                    link.Id,
                    SharedAuditOutcomes.Succeeded,
                    BeforeSnapshot: null,
                    after,
                    FilesRepositoryAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            after.Dispose();
        }

        return new FilesRepositoryExternalLinkCreateResult.Success(FilesRepositoryMapping.MapLink(link));
    }

    public async Task<FilesRepositoryExternalLinkMutationResult> UpdateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid linkId,
        RepositoryExternalLinkUpdateDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        _ = correlationId;
        var link = await LoadTrackedAsync(linkId, cancellationToken);
        if (link is null || !FilesRepositoryAuthorization.IsVisibleForLinkMutationPreCheck(caller, link))
        {
            return new FilesRepositoryExternalLinkMutationResult.NotFound();
        }

        if (!FilesRepositoryAuthorization.CanManage(caller, link.OwnerEmployeeId))
        {
            await AppendManageDeniedAsync(caller.EmployeeId, linkId, cancellationToken);
            return new FilesRepositoryExternalLinkMutationResult.Denied();
        }

        if (link.RowVersion != document.RowVersion)
        {
            return new FilesRepositoryExternalLinkMutationResult.ConcurrencyConflict();
        }

        if (link.IsArchived)
        {
            return new FilesRepositoryExternalLinkMutationResult.InvalidLifecycle(
                "An archived external link must be restored before it can be updated.");
        }

        if (!document.HasDisplayName && !document.HasUrl && !document.HasDescription)
        {
            return new FilesRepositoryExternalLinkMutationResult.Success(FilesRepositoryMapping.MapLink(link));
        }

        var nextDisplayName = link.DisplayName;
        var nextUrl = link.Url;
        var nextDescription = link.Description;
        var changedFields = new List<string>();

        if (document.HasDisplayName)
        {
            if (!FilesRepositoryExternalLinkValidator.TryNormalizeDisplayName(document.DisplayName, out var displayName, out var displayError) ||
                displayName is null)
            {
                return new FilesRepositoryExternalLinkMutationResult.ValidationFailed(displayError ?? "displayName is invalid.");
            }

            if (!string.Equals(displayName, link.DisplayName, StringComparison.Ordinal))
            {
                changedFields.Add("display_name");
                nextDisplayName = displayName;
            }
        }

        if (document.HasUrl)
        {
            if (!FilesRepositoryExternalLinkValidator.TryNormalizeUrl(document.Url, out var url, out var urlError) ||
                url is null)
            {
                return new FilesRepositoryExternalLinkMutationResult.ValidationFailed(urlError ?? "url is invalid.");
            }

            if (!string.Equals(url, link.Url, StringComparison.Ordinal))
            {
                changedFields.Add("url");
                nextUrl = url;
            }
        }

        if (document.HasDescription)
        {
            if (!FilesRepositoryExternalLinkValidator.TryNormalizeDescription(document.Description, out var description, out var descriptionError))
            {
                return new FilesRepositoryExternalLinkMutationResult.ValidationFailed(descriptionError ?? "description is invalid.");
            }

            if (!string.Equals(description, link.Description, StringComparison.Ordinal))
            {
                changedFields.Add("description");
                nextDescription = description;
            }
        }

        if (changedFields.Count == 0)
        {
            return new FilesRepositoryExternalLinkMutationResult.Success(FilesRepositoryMapping.MapLink(link));
        }

        var now = timeProvider.GetUtcNow();
        var before = FilesRepositoryAuditSnapshots.BuildSafeExternalLinkSnapshot(link);
        link.Update(nextDisplayName, nextUrl, nextDescription, now);
        var after = FilesRepositoryAuditSnapshots.BuildSafeExternalLinkSnapshot(link, changedFields);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    caller.EmployeeId,
                    FilesRepositoryAuditCodes.ModuleCode,
                    FilesRepositoryAuditCodes.ExternalLinkUpdated,
                    FilesRepositoryAuditCodes.ResourceTypeLink,
                    linkId,
                    SharedAuditOutcomes.Succeeded,
                    before,
                    after,
                    FilesRepositoryAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            database.ChangeTracker.Clear();
            return new FilesRepositoryExternalLinkMutationResult.ConcurrencyConflict();
        }
        finally
        {
            before.Dispose();
            after.Dispose();
        }

        return new FilesRepositoryExternalLinkMutationResult.Success(FilesRepositoryMapping.MapLink(link));
    }

    public Task<FilesRepositoryExternalLinkMutationResult> ArchiveAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid linkId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateLifecycleAsync(
            caller,
            linkId,
            rowVersion,
            FilesRepositoryAuditCodes.ExternalLinkArchived,
            (link, actor, now) => link.TryArchive(actor, now),
            cancellationToken);

    public Task<FilesRepositoryExternalLinkMutationResult> RestoreAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid linkId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateLifecycleAsync(
            caller,
            linkId,
            rowVersion,
            FilesRepositoryAuditCodes.ExternalLinkRestored,
            (link, _, now) => link.TryRestore(now),
            cancellationToken);

    private async Task<FilesRepositoryExternalLinkMutationResult> MutateLifecycleAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid linkId,
        Guid expectedRowVersion,
        string actionCode,
        Func<RepositoryExternalLink, Guid, DateTimeOffset, bool> mutate,
        CancellationToken cancellationToken)
    {
        var link = await LoadTrackedAsync(linkId, cancellationToken);
        if (link is null || !FilesRepositoryAuthorization.IsVisibleForLinkMutationPreCheck(caller, link))
        {
            return new FilesRepositoryExternalLinkMutationResult.NotFound();
        }

        if (!FilesRepositoryAuthorization.CanManage(caller, link.OwnerEmployeeId))
        {
            if (link.IsArchived)
            {
                return new FilesRepositoryExternalLinkMutationResult.NotFound();
            }

            await AppendManageDeniedAsync(caller.EmployeeId, linkId, cancellationToken);
            return new FilesRepositoryExternalLinkMutationResult.Denied();
        }

        if (link.RowVersion != expectedRowVersion)
        {
            return new FilesRepositoryExternalLinkMutationResult.ConcurrencyConflict();
        }

        var now = timeProvider.GetUtcNow();
        var before = FilesRepositoryAuditSnapshots.BuildSafeExternalLinkSnapshot(link);
        var changed = mutate(link, caller.EmployeeId, now);
        if (!changed)
        {
            before.Dispose();
            return new FilesRepositoryExternalLinkMutationResult.NoOp(FilesRepositoryMapping.MapLink(link));
        }

        var after = FilesRepositoryAuditSnapshots.BuildSafeExternalLinkSnapshot(link);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    caller.EmployeeId,
                    FilesRepositoryAuditCodes.ModuleCode,
                    actionCode,
                    FilesRepositoryAuditCodes.ResourceTypeLink,
                    linkId,
                    SharedAuditOutcomes.Succeeded,
                    before,
                    after,
                    FilesRepositoryAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            database.ChangeTracker.Clear();
            return new FilesRepositoryExternalLinkMutationResult.ConcurrencyConflict();
        }
        finally
        {
            before.Dispose();
            after.Dispose();
        }

        return new FilesRepositoryExternalLinkMutationResult.Success(FilesRepositoryMapping.MapLink(link));
    }

    private async Task AppendManageDeniedAsync(Guid actorEmployeeId, Guid linkId, CancellationToken cancellationToken)
    {
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actorEmployeeId,
                FilesRepositoryAuditCodes.ModuleCode,
                FilesRepositoryAuditCodes.ExternalLinkManageDenied,
                FilesRepositoryAuditCodes.ResourceTypeLink,
                linkId,
                SharedAuditOutcomes.Denied,
                BeforeSnapshot: null,
                AfterSnapshot: null,
                SnapshotSchemaVersion: null,
                timeProvider.GetUtcNow()),
            cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
    }

    private async Task<RepositoryExternalLink?> LoadTrackedAsync(Guid linkId, CancellationToken cancellationToken) =>
        await database.RepositoryExternalLinks.SingleOrDefaultAsync(link => link.Id == linkId, cancellationToken);
}
