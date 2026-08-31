using A.Square.InternalApi.Modules.ContentGovernance.Application;
using A.Square.PublicApi.Modules.ContentGovernance.Domain;
using A.Square.PublicApi.Modules.Departments.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalApi.Modules.ContentGovernance.Infrastructure;

internal sealed partial class ContentManagementService
{
    public async Task<ContentOperationResult<DepartmentContentDto>> GetDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        if (departmentId == Guid.Empty)
        {
            return NotFound<DepartmentContentDto>();
        }

        var root = await dbContext.Set<Department>()
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == departmentId, cancellationToken);
        return root is null
            ? NotFound<DepartmentContentDto>()
            : ContentOperationResult<DepartmentContentDto>.Success(
                await MapDepartmentAsync(root, cancellationToken));
    }

    public async Task<ContentOperationResult<DepartmentContentDto>> SaveDepartmentDraftAsync(
        Guid departmentId,
        SaveDepartmentDraftCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken) =>
        await SaveDepartmentDraftCoreAsync(departmentId, command, actor, "Save", cancellationToken);

    private async Task<ContentOperationResult<DepartmentContentDto>> SaveDepartmentDraftCoreAsync(
        Guid departmentId,
        SaveDepartmentDraftCommand command,
        ContentActorContext actor,
        string auditAction,
        CancellationToken cancellationToken)
    {
        if (departmentId == Guid.Empty
            || !IsValidActor(actor)
            || !TryNormalizeDepartment(command, out var normalized))
        {
            return Validation<DepartmentContentDto>();
        }

        if (!await MutationIsReadyAsync(cancellationToken))
        {
            return DependencyUnavailable<DepartmentContentDto>();
        }

        var root = await dbContext.Set<Department>()
            .SingleOrDefaultAsync(item => item.Id == departmentId, cancellationToken);
        if (root is null || root.IsArchived)
        {
            return NotFound<DepartmentContentDto>();
        }

        if (root.RowVersion != command.ExpectedVersion)
        {
            return Conflict<DepartmentContentDto>();
        }

        var revisionId = Guid.NewGuid();
        var now = UtcNow();
        dbContext.Set<DepartmentRevision>().Add(new DepartmentRevision
        {
            Id = revisionId,
            DepartmentId = root.Id,
            SchemaVersion = 1,
            ContentChecksum = Checksum(normalized),
            Name = normalized.Name,
            Summary = normalized.Summary,
            Description = normalized.Description,
            Tagline = normalized.Tagline,
            ShortDescription = normalized.ShortDescription,
            ListingTitle = normalized.ListingTitle,
            ListingBody = normalized.ListingBody,
            LeadershipParagraph = normalized.LeadershipParagraph,
            CreatedAt = now,
            CreatedByTenantId = actor.TenantId,
            CreatedByObjectId = actor.ObjectId,
        });
        dbContext.Set<DepartmentFeatureRevision>().AddRange(normalized.Features.Select(feature =>
            new DepartmentFeatureRevision
            {
                Id = Guid.NewGuid(),
                DepartmentRevisionId = revisionId,
                Title = feature.Title,
                Description = feature.Description,
                DisplayOrder = feature.DisplayOrder,
            }));
        root.ActiveDraftRevisionId = revisionId;
        root.RowVersion++;
        root.UpdatedAt = now;
        AddAudit(auditAction, "Department", root.Id, revisionId, actor);

        return await SaveAsync(
            async () => (await GetDepartmentAsync(root.Id, cancellationToken)).Value!,
            cancellationToken);
    }

    public async Task<ContentOperationResult<DepartmentContentDto>> RestoreDepartmentDraftAsync(
        Guid departmentId,
        RestoreContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken)
    {
        if (departmentId == Guid.Empty
            || command.RevisionId == Guid.Empty
            || command.ExpectedVersion < 0
            || !IsValidActor(actor))
        {
            return Validation<DepartmentContentDto>();
        }

        if (!await MutationIsReadyAsync(cancellationToken))
        {
            return DependencyUnavailable<DepartmentContentDto>();
        }

        var revision = await LoadDepartmentRevisionAsync(command.RevisionId, cancellationToken);
        if (revision is null)
        {
            return NotFound<DepartmentContentDto>();
        }

        var ownsRevision = await dbContext.Set<DepartmentRevision>()
            .AsNoTracking()
            .AnyAsync(
                item => item.Id == command.RevisionId && item.DepartmentId == departmentId,
                cancellationToken);
        if (!ownsRevision)
        {
            return NotFound<DepartmentContentDto>();
        }

        var save = new SaveDepartmentDraftCommand(
            command.ExpectedVersion,
            revision.Name,
            revision.Summary,
            revision.Description,
            revision.Tagline,
            revision.ShortDescription,
            revision.ListingTitle,
            revision.ListingBody,
            revision.LeadershipParagraph,
            revision.Features);
        return await SaveDepartmentDraftCoreAsync(
            departmentId,
            save,
            actor,
            "Restore",
            cancellationToken);
    }

    public async Task<ContentOperationResult<DepartmentContentDto>> PublishDepartmentAsync(
        Guid departmentId,
        PublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken)
    {
        if (departmentId == Guid.Empty || command.RevisionId == Guid.Empty || !IsValidActor(actor))
        {
            return Validation<DepartmentContentDto>();
        }

        if (!await MutationIsReadyAsync(cancellationToken))
        {
            return DependencyUnavailable<DepartmentContentDto>();
        }

        var root = await dbContext.Set<Department>()
            .SingleOrDefaultAsync(item => item.Id == departmentId, cancellationToken);
        if (root is null || root.IsArchived)
        {
            return NotFound<DepartmentContentDto>();
        }

        if (root.RowVersion != command.ExpectedVersion
            || root.ActiveDraftRevisionId != command.RevisionId)
        {
            return Conflict<DepartmentContentDto>();
        }

        var revision = await LoadDepartmentRevisionAsync(command.RevisionId, cancellationToken);
        if (revision is null || !DepartmentIsPublicationComplete(revision))
        {
            return Validation<DepartmentContentDto>();
        }

        var eventId = Guid.NewGuid();
        var now = UtcNow();
        dbContext.Set<DepartmentPublicationEvent>().Add(new DepartmentPublicationEvent
        {
            Id = eventId,
            DepartmentId = root.Id,
            DepartmentRevisionId = command.RevisionId,
            ActorKind = PublicationActorKinds.Human,
            EntraTenantId = actor.TenantId,
            ActorObjectId = actor.ObjectId,
            CorrelationId = actor.CorrelationId,
            PublishedAt = now,
        });
        root.PublishedRevisionId = command.RevisionId;
        root.PublishedEventId = eventId;
        root.ActiveDraftRevisionId = null;
        root.IsPublished = true;
        root.RowVersion++;
        root.UpdatedAt = now;
        AddAudit("Publish", "Department", root.Id, command.RevisionId, actor);

        return await SaveAsync(
            async () => (await GetDepartmentAsync(root.Id, cancellationToken)).Value!,
            cancellationToken);
    }

    public async Task<ContentOperationResult<DepartmentContentDto>> UnpublishDepartmentAsync(
        Guid departmentId,
        UnpublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken)
    {
        if (departmentId == Guid.Empty || command.ExpectedVersion < 0 || !IsValidActor(actor))
        {
            return Validation<DepartmentContentDto>();
        }

        if (!await MutationIsReadyAsync(cancellationToken))
        {
            return DependencyUnavailable<DepartmentContentDto>();
        }

        var root = await dbContext.Set<Department>()
            .SingleOrDefaultAsync(item => item.Id == departmentId, cancellationToken);
        if (root is null || root.IsArchived)
        {
            return NotFound<DepartmentContentDto>();
        }

        if (root.RowVersion != command.ExpectedVersion)
        {
            return Conflict<DepartmentContentDto>();
        }

        root.PublishedRevisionId = null;
        root.PublishedEventId = null;
        root.IsPublished = false;
        root.RowVersion++;
        root.UpdatedAt = UtcNow();
        AddAudit("Unpublish", "Department", root.Id, null, actor);

        return await SaveAsync(
            async () => (await GetDepartmentAsync(root.Id, cancellationToken)).Value!,
            cancellationToken);
    }

    private async Task<DepartmentContentDto> MapDepartmentAsync(
        Department root,
        CancellationToken cancellationToken)
    {
        var ids = new[] { root.ActiveDraftRevisionId, root.PublishedRevisionId }
            .OfType<Guid>()
            .Distinct()
            .ToArray();
        var revisions = new Dictionary<Guid, DepartmentRevisionDto>();
        foreach (var id in ids)
        {
            var revision = await LoadDepartmentRevisionAsync(id, cancellationToken);
            if (revision is not null)
            {
                revisions[id] = revision;
            }
        }

        return new DepartmentContentDto(
            root.Id,
            root.Slug,
            root.PublicRouteKey!,
            root.RowVersion,
            root.IsArchived,
            root.ActiveDraftRevisionId is { } draftId ? revisions.GetValueOrDefault(draftId) : null,
            root.PublishedRevisionId is { } publishedId ? revisions.GetValueOrDefault(publishedId) : null);
    }

    private async Task<DepartmentRevisionDto?> LoadDepartmentRevisionAsync(
        Guid revisionId,
        CancellationToken cancellationToken)
    {
        var revision = await dbContext.Set<DepartmentRevision>()
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == revisionId, cancellationToken);
        if (revision is null)
        {
            return null;
        }

        var features = await dbContext.Set<DepartmentFeatureRevision>()
            .AsNoTracking()
            .Where(feature => feature.DepartmentRevisionId == revisionId)
            .OrderBy(feature => feature.DisplayOrder)
            .ThenBy(feature => feature.Id)
            .Select(feature => new DepartmentFeatureContentDto(
                feature.Title,
                feature.Description,
                feature.DisplayOrder))
            .ToArrayAsync(cancellationToken);
        return new DepartmentRevisionDto(
            revision.Id,
            revision.Name,
            revision.Summary,
            revision.Description,
            revision.Tagline,
            revision.ShortDescription,
            revision.ListingTitle,
            revision.ListingBody,
            revision.LeadershipParagraph,
            features,
            revision.CreatedAt);
    }

    internal static bool TryNormalizeDepartment(
        SaveDepartmentDraftCommand command,
        out SaveDepartmentDraftCommand normalized)
    {
        normalized = command;
        if (command.ExpectedVersion < 0
            || command.Features is null
            || command.Features.Count > 100
            || !TryNormalize(command.Name, 160, false, out var name)
            || !TryNormalize(command.Summary, 2000, false, out var summary)
            || !TryNormalize(command.Description, 16000, false, out var description)
            || !TryNormalize(command.Tagline, 500, false, out var tagline)
            || !TryNormalize(command.ShortDescription, 4000, false, out var shortDescription)
            || !TryNormalize(command.ListingTitle, 500, false, out var listingTitle)
            || !TryNormalize(command.ListingBody, 8000, false, out var listingBody)
            || !TryNormalize(command.LeadershipParagraph, 4000, false, out var leadership))
        {
            return false;
        }

        var features = new List<DepartmentFeatureContentDto>(command.Features.Count);
        foreach (var feature in command.Features)
        {
            if (feature.DisplayOrder is < 0 or >= 1_000_000
                || !TryNormalize(feature.Title, 160, false, out var title)
                || !TryNormalize(feature.Description, 4000, false, out var featureDescription))
            {
                return false;
            }

            features.Add(feature with { Title = title!, Description = featureDescription });
        }

        if (features.Select(feature => feature.DisplayOrder).Distinct().Count() != features.Count)
        {
            return false;
        }

        normalized = command with
        {
            Name = name!,
            Summary = summary!,
            Description = description!,
            Tagline = tagline!,
            ShortDescription = shortDescription,
            ListingTitle = listingTitle,
            ListingBody = listingBody,
            LeadershipParagraph = leadership,
            Features = features,
        };
        return true;
    }

    internal static bool DepartmentIsPublicationComplete(DepartmentRevisionDto revision) =>
        !string.IsNullOrWhiteSpace(revision.Name)
        && !string.IsNullOrWhiteSpace(revision.Summary)
        && !string.IsNullOrWhiteSpace(revision.Description)
        && !string.IsNullOrWhiteSpace(revision.Tagline)
        && !string.IsNullOrWhiteSpace(revision.LeadershipParagraph)
        && revision.Features.All(feature => !string.IsNullOrWhiteSpace(feature.Title));
}
