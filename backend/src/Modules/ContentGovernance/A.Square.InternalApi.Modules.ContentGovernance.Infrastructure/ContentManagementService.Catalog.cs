using A.Square.InternalApi.Modules.ContentGovernance.Application;
using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Modules.ContentGovernance.Domain;
using A.Square.PublicApi.Modules.Departments.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalApi.Modules.ContentGovernance.Infrastructure;

internal sealed partial class ContentManagementService
{
    public async Task<ContentOperationResult<ContentCatalogDto>> GetCatalogAsync(
        ContentCatalogKind kind,
        CancellationToken cancellationToken) => kind switch
        {
            ContentCatalogKind.Departments => await GetDepartmentCatalogAsync(cancellationToken),
            ContentCatalogKind.Contacts => await GetContactCatalogAsync(cancellationToken),
            _ => NotFound<ContentCatalogDto>(),
        };

    public async Task<ContentOperationResult<ContentCatalogDto>> SaveCatalogDraftAsync(
        ContentCatalogKind kind,
        SaveCatalogDraftCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken)
    {
        if (!IsValidActor(actor)
            || command.ExpectedVersion < 0
            || command.SubjectIds is null
            || command.SubjectIds.Count is < 1 or > 100
            || command.SubjectIds.Any(id => id == Guid.Empty)
            || command.SubjectIds.Distinct().Count() != command.SubjectIds.Count)
        {
            return Validation<ContentCatalogDto>();
        }

        if (!await MutationIsReadyAsync(cancellationToken))
        {
            return DependencyUnavailable<ContentCatalogDto>();
        }

        return kind switch
        {
            ContentCatalogKind.Departments => await SaveDepartmentCatalogDraftAsync(
                command,
                actor,
                cancellationToken),
            ContentCatalogKind.Contacts => await SaveContactCatalogDraftAsync(
                command,
                actor,
                cancellationToken),
            _ => NotFound<ContentCatalogDto>(),
        };
    }

    public async Task<ContentOperationResult<ContentCatalogDto>> PublishCatalogAsync(
        ContentCatalogKind kind,
        PublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken)
    {
        if (!IsValidActor(actor) || command.RevisionId == Guid.Empty || command.ExpectedVersion < 0)
        {
            return Validation<ContentCatalogDto>();
        }

        if (!await MutationIsReadyAsync(cancellationToken))
        {
            return DependencyUnavailable<ContentCatalogDto>();
        }

        return kind switch
        {
            ContentCatalogKind.Departments => await PublishDepartmentCatalogAsync(
                command,
                actor,
                cancellationToken),
            ContentCatalogKind.Contacts => await PublishContactCatalogAsync(
                command,
                actor,
                cancellationToken),
            _ => NotFound<ContentCatalogDto>(),
        };
    }

    private async Task<ContentOperationResult<ContentCatalogDto>> GetDepartmentCatalogAsync(
        CancellationToken cancellationToken)
    {
        var root = await dbContext.Set<DepartmentCatalog>()
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        return root is null
            ? NotFound<ContentCatalogDto>()
            : ContentOperationResult<ContentCatalogDto>.Success(
                new ContentCatalogDto(
                    root.Id,
                    ContentCatalogKind.Departments,
                    root.RowVersion,
                    root.IsArchived,
                    await LoadDepartmentCatalogRevisionAsync(root.ActiveDraftRevisionId, cancellationToken),
                    await LoadDepartmentCatalogRevisionAsync(root.PublishedRevisionId, cancellationToken)));
    }

    private async Task<ContentOperationResult<ContentCatalogDto>> GetContactCatalogAsync(
        CancellationToken cancellationToken)
    {
        var root = await dbContext.Set<ContactCatalog>()
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        return root is null
            ? NotFound<ContentCatalogDto>()
            : ContentOperationResult<ContentCatalogDto>.Success(
                new ContentCatalogDto(
                    root.Id,
                    ContentCatalogKind.Contacts,
                    root.RowVersion,
                    root.IsArchived,
                    await LoadContactCatalogRevisionAsync(root.ActiveDraftRevisionId, cancellationToken),
                    await LoadContactCatalogRevisionAsync(root.PublishedRevisionId, cancellationToken)));
    }

    private async Task<ContentOperationResult<ContentCatalogDto>> SaveDepartmentCatalogDraftAsync(
        SaveCatalogDraftCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken)
    {
        var root = await dbContext.Set<DepartmentCatalog>().SingleOrDefaultAsync(cancellationToken);
        if (root is null || root.IsArchived)
        {
            return NotFound<ContentCatalogDto>();
        }

        if (root.RowVersion != command.ExpectedVersion)
        {
            return Conflict<ContentCatalogDto>();
        }

        var subjectCount = await dbContext.Set<Department>()
            .CountAsync(
                department => command.SubjectIds.Contains(department.Id) && !department.IsArchived,
                cancellationToken);
        if (subjectCount != command.SubjectIds.Count)
        {
            return Validation<ContentCatalogDto>();
        }

        var revisionId = Guid.NewGuid();
        var now = UtcNow();
        dbContext.Set<DepartmentCatalogRevision>().Add(new DepartmentCatalogRevision
        {
            Id = revisionId,
            DepartmentCatalogId = root.Id,
            SchemaVersion = 1,
            ContentChecksum = Checksum(command.SubjectIds),
            CreatedAt = now,
            CreatedByTenantId = actor.TenantId,
            CreatedByObjectId = actor.ObjectId,
        });
        dbContext.Set<DepartmentCatalogEntry>().AddRange(command.SubjectIds.Select((subjectId, index) =>
            new DepartmentCatalogEntry
            {
                Id = Guid.NewGuid(),
                DepartmentCatalogRevisionId = revisionId,
                DepartmentId = subjectId,
                DisplayOrder = index,
            }));
        root.ActiveDraftRevisionId = revisionId;
        root.RowVersion++;
        root.UpdatedAt = now;
        AddAudit("Save", "DepartmentCatalog", root.Id, revisionId, actor);
        return await SaveAsync(
            async () => (await GetDepartmentCatalogAsync(cancellationToken)).Value!,
            cancellationToken);
    }

    private async Task<ContentOperationResult<ContentCatalogDto>> SaveContactCatalogDraftAsync(
        SaveCatalogDraftCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken)
    {
        var root = await dbContext.Set<ContactCatalog>().SingleOrDefaultAsync(cancellationToken);
        if (root is null || root.IsArchived)
        {
            return NotFound<ContentCatalogDto>();
        }

        if (root.RowVersion != command.ExpectedVersion)
        {
            return Conflict<ContentCatalogDto>();
        }

        var subjectCount = await dbContext.Set<ContactChannel>()
            .CountAsync(
                channel => command.SubjectIds.Contains(channel.Id) && !channel.IsArchived,
                cancellationToken);
        if (subjectCount != command.SubjectIds.Count)
        {
            return Validation<ContentCatalogDto>();
        }

        var revisionId = Guid.NewGuid();
        var now = UtcNow();
        dbContext.Set<ContactCatalogRevision>().Add(new ContactCatalogRevision
        {
            Id = revisionId,
            ContactCatalogId = root.Id,
            SchemaVersion = 1,
            ContentChecksum = Checksum(command.SubjectIds),
            CreatedAt = now,
            CreatedByTenantId = actor.TenantId,
            CreatedByObjectId = actor.ObjectId,
        });
        dbContext.Set<ContactCatalogEntry>().AddRange(command.SubjectIds.Select((subjectId, index) =>
            new ContactCatalogEntry
            {
                Id = Guid.NewGuid(),
                ContactCatalogRevisionId = revisionId,
                ContactChannelId = subjectId,
                DisplayOrder = index,
            }));
        root.ActiveDraftRevisionId = revisionId;
        root.RowVersion++;
        root.UpdatedAt = now;
        AddAudit("Save", "ContactCatalog", root.Id, revisionId, actor);
        return await SaveAsync(
            async () => (await GetContactCatalogAsync(cancellationToken)).Value!,
            cancellationToken);
    }

    private async Task<ContentOperationResult<ContentCatalogDto>> PublishDepartmentCatalogAsync(
        PublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken)
    {
        var root = await dbContext.Set<DepartmentCatalog>().SingleOrDefaultAsync(cancellationToken);
        if (root is null || root.IsArchived)
        {
            return NotFound<ContentCatalogDto>();
        }

        if (root.RowVersion != command.ExpectedVersion
            || root.ActiveDraftRevisionId != command.RevisionId)
        {
            return Conflict<ContentCatalogDto>();
        }

        var entries = await dbContext.Set<DepartmentCatalogEntry>()
            .AsNoTracking()
            .Where(entry => entry.DepartmentCatalogRevisionId == command.RevisionId)
            .OrderBy(entry => entry.DisplayOrder)
            .Select(entry => entry.DepartmentId)
            .ToArrayAsync(cancellationToken);
        var orderedSlugs = await OrderedDepartmentSlugsAsync(entries, cancellationToken);
        if (!orderedSlugs.SequenceEqual(
                new[] { "it-solutions", "marketing", "event-coordination" },
                StringComparer.Ordinal))
        {
            return Validation<ContentCatalogDto>();
        }

        var eventId = Guid.NewGuid();
        var now = UtcNow();
        dbContext.Set<DepartmentCatalogPublicationEvent>().Add(new DepartmentCatalogPublicationEvent
        {
            Id = eventId,
            DepartmentCatalogId = root.Id,
            DepartmentCatalogRevisionId = command.RevisionId,
            ActorKind = PublicationActorKinds.Human,
            EntraTenantId = actor.TenantId,
            ActorObjectId = actor.ObjectId,
            CorrelationId = actor.CorrelationId,
            PublishedAt = now,
        });
        root.PublishedRevisionId = command.RevisionId;
        root.PublishedEventId = eventId;
        root.ActiveDraftRevisionId = null;
        root.RowVersion++;
        root.UpdatedAt = now;
        AddAudit("Publish", "DepartmentCatalog", root.Id, command.RevisionId, actor);
        return await SaveAsync(
            async () => (await GetDepartmentCatalogAsync(cancellationToken)).Value!,
            cancellationToken);
    }

    private async Task<ContentOperationResult<ContentCatalogDto>> PublishContactCatalogAsync(
        PublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken)
    {
        var root = await dbContext.Set<ContactCatalog>().SingleOrDefaultAsync(cancellationToken);
        if (root is null || root.IsArchived)
        {
            return NotFound<ContentCatalogDto>();
        }

        if (root.RowVersion != command.ExpectedVersion
            || root.ActiveDraftRevisionId != command.RevisionId)
        {
            return Conflict<ContentCatalogDto>();
        }

        var entries = await dbContext.Set<ContactCatalogEntry>()
            .AsNoTracking()
            .Where(entry => entry.ContactCatalogRevisionId == command.RevisionId)
            .OrderBy(entry => entry.DisplayOrder)
            .Select(entry => entry.ContactChannelId)
            .ToArrayAsync(cancellationToken);
        var orderedKeys = await OrderedContactKeysAsync(entries, cancellationToken);
        if (!orderedKeys.SequenceEqual(new[] { "email", "instagram" }, StringComparer.Ordinal))
        {
            return Validation<ContentCatalogDto>();
        }

        var eventId = Guid.NewGuid();
        var now = UtcNow();
        dbContext.Set<ContactCatalogPublicationEvent>().Add(new ContactCatalogPublicationEvent
        {
            Id = eventId,
            ContactCatalogId = root.Id,
            ContactCatalogRevisionId = command.RevisionId,
            ActorKind = PublicationActorKinds.Human,
            EntraTenantId = actor.TenantId,
            ActorObjectId = actor.ObjectId,
            CorrelationId = actor.CorrelationId,
            PublishedAt = now,
        });
        root.PublishedRevisionId = command.RevisionId;
        root.PublishedEventId = eventId;
        root.ActiveDraftRevisionId = null;
        root.RowVersion++;
        root.UpdatedAt = now;
        AddAudit("Publish", "ContactCatalog", root.Id, command.RevisionId, actor);
        return await SaveAsync(
            async () => (await GetContactCatalogAsync(cancellationToken)).Value!,
            cancellationToken);
    }

    private async Task<CatalogRevisionDto?> LoadDepartmentCatalogRevisionAsync(
        Guid? revisionId,
        CancellationToken cancellationToken)
    {
        if (revisionId is null)
        {
            return null;
        }

        var revision = await dbContext.Set<DepartmentCatalogRevision>()
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == revisionId, cancellationToken);
        if (revision is null)
        {
            return null;
        }

        var entries = await dbContext.Set<DepartmentCatalogEntry>()
            .AsNoTracking()
            .Where(entry => entry.DepartmentCatalogRevisionId == revisionId)
            .OrderBy(entry => entry.DisplayOrder)
            .ThenBy(entry => entry.Id)
            .Select(entry => new CatalogEntryDto(entry.DepartmentId, entry.DisplayOrder))
            .ToArrayAsync(cancellationToken);
        return new CatalogRevisionDto(revision.Id, entries, revision.CreatedAt);
    }

    private async Task<CatalogRevisionDto?> LoadContactCatalogRevisionAsync(
        Guid? revisionId,
        CancellationToken cancellationToken)
    {
        if (revisionId is null)
        {
            return null;
        }

        var revision = await dbContext.Set<ContactCatalogRevision>()
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == revisionId, cancellationToken);
        if (revision is null)
        {
            return null;
        }

        var entries = await dbContext.Set<ContactCatalogEntry>()
            .AsNoTracking()
            .Where(entry => entry.ContactCatalogRevisionId == revisionId)
            .OrderBy(entry => entry.DisplayOrder)
            .ThenBy(entry => entry.Id)
            .Select(entry => new CatalogEntryDto(entry.ContactChannelId, entry.DisplayOrder))
            .ToArrayAsync(cancellationToken);
        return new CatalogRevisionDto(revision.Id, entries, revision.CreatedAt);
    }

    private async Task<string[]> OrderedDepartmentSlugsAsync(
        IReadOnlyList<Guid> orderedIds,
        CancellationToken cancellationToken)
    {
        var roots = await dbContext.Set<Department>()
            .AsNoTracking()
            .Where(item => orderedIds.Contains(item.Id) && !item.IsArchived && item.PublishedRevisionId != null)
            .Select(item => new { item.Id, item.Slug })
            .ToDictionaryAsync(item => item.Id, item => item.Slug, cancellationToken);
        return orderedIds.Where(roots.ContainsKey).Select(id => roots[id]).ToArray();
    }

    private async Task<string[]> OrderedContactKeysAsync(
        IReadOnlyList<Guid> orderedIds,
        CancellationToken cancellationToken)
    {
        var roots = await dbContext.Set<ContactChannel>()
            .AsNoTracking()
            .Where(item => orderedIds.Contains(item.Id) && !item.IsArchived && item.PublishedRevisionId != null)
            .Select(item => new { item.Id, item.CanonicalChannelKey })
            .ToDictionaryAsync(item => item.Id, item => item.CanonicalChannelKey!, cancellationToken);
        return orderedIds.Where(roots.ContainsKey).Select(id => roots[id]).ToArray();
    }
}
