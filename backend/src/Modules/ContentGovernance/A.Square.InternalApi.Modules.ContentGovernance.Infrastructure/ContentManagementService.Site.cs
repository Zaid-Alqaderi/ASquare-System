using A.Square.InternalApi.Modules.ContentGovernance.Application;
using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Modules.ContentGovernance.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalApi.Modules.ContentGovernance.Infrastructure;

internal sealed partial class ContentManagementService
{
    public async Task<ContentOperationResult<SiteContentDto>> GetSiteAsync(
        CancellationToken cancellationToken)
    {
        var root = await dbContext.Set<CompanyProfile>()
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        return root is null
            ? NotFound<SiteContentDto>()
            : ContentOperationResult<SiteContentDto>.Success(
                await MapSiteAsync(root, cancellationToken));
    }

    public async Task<ContentOperationResult<ContentHistoryPageDto>> GetSiteHistoryAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (page < 1 || pageSize is < 1 or > 100)
        {
            return Validation<ContentHistoryPageDto>();
        }

        var offset = (long)(page - 1) * pageSize;
        if (offset > int.MaxValue)
        {
            return Validation<ContentHistoryPageDto>();
        }

        var root = await dbContext.Set<CompanyProfile>()
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        if (root is null)
        {
            return NotFound<ContentHistoryPageDto>();
        }

        var revisions = dbContext.Set<CompanyProfileRevision>()
            .AsNoTracking()
            .Where(revision => revision.CompanyProfileId == root.Id);
        var totalCount = await revisions.CountAsync(cancellationToken);
        var revisionRows = await revisions
            .OrderByDescending(revision => revision.CreatedAt)
            .ThenByDescending(revision => revision.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .Select(revision => new
            {
                revision.Id,
                revision.CreatedAt,
                revision.CreatedByTenantId,
                revision.CreatedByObjectId,
            })
            .ToArrayAsync(cancellationToken);
        var revisionIds = revisionRows.Select(revision => revision.Id).ToArray();
        var publicationEvents = await dbContext.Set<CompanyProfilePublicationEvent>()
            .AsNoTracking()
            .Where(publication => revisionIds.Contains(publication.CompanyProfileRevisionId))
            .OrderByDescending(publication => publication.PublishedAt)
            .ThenByDescending(publication => publication.Id)
            .ToArrayAsync(cancellationToken);
        var latestPublicationByRevision = publicationEvents
            .GroupBy(publication => publication.CompanyProfileRevisionId)
            .ToDictionary(group => group.Key, group => group.First());
        var items = revisionRows.Select(revision =>
        {
            var publication = latestPublicationByRevision.GetValueOrDefault(revision.Id);
            return new ContentRevisionMetadataDto(
                revision.Id,
                revision.CreatedAt,
                revision.CreatedByTenantId,
                revision.CreatedByObjectId,
                revision.Id == root.ActiveDraftRevisionId,
                revision.Id == root.PublishedRevisionId,
                publication?.Id,
                publication?.PublishedAt,
                publication?.EntraTenantId,
                publication?.ActorObjectId);
        }).ToArray();
        return ContentOperationResult<ContentHistoryPageDto>.Success(
            new ContentHistoryPageDto(items, page, pageSize, totalCount));
    }

    public async Task<ContentOperationResult<SiteContentDto>> SaveSiteDraftAsync(
        SaveSiteDraftCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken) =>
        await SaveSiteDraftCoreAsync(command, actor, "Save", cancellationToken);

    private async Task<ContentOperationResult<SiteContentDto>> SaveSiteDraftCoreAsync(
        SaveSiteDraftCommand command,
        ContentActorContext actor,
        string auditAction,
        CancellationToken cancellationToken)
    {
        if (!IsValidActor(actor) || !TryNormalizeSite(command, out var normalized))
        {
            return Validation<SiteContentDto>();
        }

        if (!await MutationIsReadyAsync(cancellationToken))
        {
            return DependencyUnavailable<SiteContentDto>();
        }

        var root = await dbContext.Set<CompanyProfile>().SingleOrDefaultAsync(cancellationToken);
        if (root is null || root.IsArchived)
        {
            return NotFound<SiteContentDto>();
        }

        if (root.RowVersion != command.ExpectedVersion)
        {
            return Conflict<SiteContentDto>();
        }

        var revisionId = Guid.NewGuid();
        var now = UtcNow();
        dbContext.Set<CompanyProfileRevision>().Add(new CompanyProfileRevision
        {
            Id = revisionId,
            CompanyProfileId = root.Id,
            SchemaVersion = 1,
            ContentChecksum = Checksum(normalized),
            Name = normalized.Name,
            Tagline = normalized.Tagline,
            Definition = normalized.Definition,
            Story = normalized.Story,
            Vision = normalized.Vision,
            HomeHeroHeadline = normalized.HomeHeroHeadline,
            HomeHeroBody = normalized.HomeHeroBody,
            CreatedAt = now,
            CreatedByTenantId = actor.TenantId,
            CreatedByObjectId = actor.ObjectId,
        });
        dbContext.Set<HomeContentBlockRevision>().AddRange(normalized.HomeBlocks.Select(block =>
            new HomeContentBlockRevision
            {
                Id = Guid.NewGuid(),
                CompanyProfileRevisionId = revisionId,
                BlockKind = block.Kind,
                Title = block.Title,
                Description = block.Description,
                DisplayOrder = block.DisplayOrder,
            }));
        dbContext.Set<CompanyValueRevision>().AddRange(normalized.Values.Select(value =>
            new CompanyValueRevision
            {
                Id = Guid.NewGuid(),
                CompanyProfileRevisionId = revisionId,
                Title = value.Title,
                Description = value.Description,
                DisplayOrder = value.DisplayOrder,
            }));
        root.ActiveDraftRevisionId = revisionId;
        root.RowVersion++;
        root.UpdatedAt = now;
        AddAudit(auditAction, "CompanyProfile", root.Id, revisionId, actor);

        return await SaveAsync(
            async () => (await GetSiteAsync(cancellationToken)).Value!,
            cancellationToken);
    }

    public async Task<ContentOperationResult<SiteContentDto>> RestoreSiteDraftAsync(
        RestoreContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken)
    {
        if (!IsValidActor(actor) || command.RevisionId == Guid.Empty || command.ExpectedVersion < 0)
        {
            return Validation<SiteContentDto>();
        }

        if (!await MutationIsReadyAsync(cancellationToken))
        {
            return DependencyUnavailable<SiteContentDto>();
        }

        var revision = await LoadSiteRevisionAsync(command.RevisionId, cancellationToken);
        if (revision is null)
        {
            return NotFound<SiteContentDto>();
        }

        var save = new SaveSiteDraftCommand(
            command.ExpectedVersion,
            revision.Name,
            revision.Tagline,
            revision.Definition,
            revision.Story,
            revision.Vision,
            revision.HomeHeroHeadline,
            revision.HomeHeroBody,
            revision.HomeBlocks,
            revision.Values);
        return await SaveSiteDraftCoreAsync(save, actor, "Restore", cancellationToken);
    }

    public async Task<ContentOperationResult<SiteContentDto>> PublishSiteAsync(
        PublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken)
    {
        if (!IsValidActor(actor) || command.RevisionId == Guid.Empty)
        {
            return Validation<SiteContentDto>();
        }

        if (!await MutationIsReadyAsync(cancellationToken))
        {
            return DependencyUnavailable<SiteContentDto>();
        }

        var root = await dbContext.Set<CompanyProfile>().SingleOrDefaultAsync(cancellationToken);
        if (root is null || root.IsArchived)
        {
            return NotFound<SiteContentDto>();
        }

        if (root.RowVersion != command.ExpectedVersion
            || root.ActiveDraftRevisionId != command.RevisionId)
        {
            return Conflict<SiteContentDto>();
        }

        var revision = await LoadSiteRevisionAsync(command.RevisionId, cancellationToken);
        if (revision is null || !SiteIsPublicationComplete(revision))
        {
            return Validation<SiteContentDto>();
        }

        var eventId = Guid.NewGuid();
        var now = UtcNow();
        dbContext.Set<CompanyProfilePublicationEvent>().Add(new CompanyProfilePublicationEvent
        {
            Id = eventId,
            CompanyProfileId = root.Id,
            CompanyProfileRevisionId = command.RevisionId,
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
        AddAudit("Publish", "CompanyProfile", root.Id, command.RevisionId, actor);

        return await SaveAsync(
            async () => (await GetSiteAsync(cancellationToken)).Value!,
            cancellationToken);
    }

    public async Task<ContentOperationResult<SiteContentDto>> UnpublishSiteAsync(
        UnpublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken)
    {
        if (!IsValidActor(actor))
        {
            return Validation<SiteContentDto>();
        }

        if (!await MutationIsReadyAsync(cancellationToken))
        {
            return DependencyUnavailable<SiteContentDto>();
        }

        var root = await dbContext.Set<CompanyProfile>().SingleOrDefaultAsync(cancellationToken);
        if (root is null || root.IsArchived)
        {
            return NotFound<SiteContentDto>();
        }

        if (root.RowVersion != command.ExpectedVersion)
        {
            return Conflict<SiteContentDto>();
        }

        root.PublishedRevisionId = null;
        root.PublishedEventId = null;
        root.IsPublished = false;
        root.RowVersion++;
        root.UpdatedAt = UtcNow();
        AddAudit("Unpublish", "CompanyProfile", root.Id, null, actor);

        return await SaveAsync(
            async () => (await GetSiteAsync(cancellationToken)).Value!,
            cancellationToken);
    }

    private async Task<SiteContentDto> MapSiteAsync(
        CompanyProfile root,
        CancellationToken cancellationToken)
    {
        var ids = new[] { root.ActiveDraftRevisionId, root.PublishedRevisionId }
            .OfType<Guid>()
            .Distinct()
            .ToArray();
        var revisions = new Dictionary<Guid, SiteRevisionDto>();
        foreach (var id in ids)
        {
            var revision = await LoadSiteRevisionAsync(id, cancellationToken);
            if (revision is not null)
            {
                revisions[id] = revision;
            }
        }

        return new SiteContentDto(
            root.Id,
            root.RowVersion,
            root.IsArchived,
            root.ActiveDraftRevisionId is { } draftId ? revisions.GetValueOrDefault(draftId) : null,
            root.PublishedRevisionId is { } publishedId ? revisions.GetValueOrDefault(publishedId) : null);
    }

    private async Task<SiteRevisionDto?> LoadSiteRevisionAsync(
        Guid revisionId,
        CancellationToken cancellationToken)
    {
        var revision = await dbContext.Set<CompanyProfileRevision>()
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == revisionId, cancellationToken);
        if (revision is null)
        {
            return null;
        }

        var blocks = await dbContext.Set<HomeContentBlockRevision>()
            .AsNoTracking()
            .Where(block => block.CompanyProfileRevisionId == revisionId)
            .OrderBy(block => block.DisplayOrder)
            .ThenBy(block => block.Id)
            .Select(block => new HomeBlockContentDto(
                block.BlockKind,
                block.Title,
                block.Description,
                block.DisplayOrder))
            .ToArrayAsync(cancellationToken);
        var values = await dbContext.Set<CompanyValueRevision>()
            .AsNoTracking()
            .Where(value => value.CompanyProfileRevisionId == revisionId)
            .OrderBy(value => value.DisplayOrder)
            .ThenBy(value => value.Id)
            .Select(value => new CompanyValueContentDto(
                value.Title,
                value.Description,
                value.DisplayOrder))
            .ToArrayAsync(cancellationToken);
        return new SiteRevisionDto(
            revision.Id,
            revision.Name,
            revision.Tagline,
            revision.Definition,
            revision.Story,
            revision.Vision,
            revision.HomeHeroHeadline,
            revision.HomeHeroBody,
            blocks,
            values,
            revision.CreatedAt);
    }

    internal static bool TryNormalizeSite(
        SaveSiteDraftCommand command,
        out SaveSiteDraftCommand normalized)
    {
        normalized = command;
        if (command.ExpectedVersion < 0
            || command.HomeBlocks is null
            || command.Values is null
            || command.HomeBlocks.Count > 4
            || command.Values.Count > 100
            || !TryNormalize(command.Name, 160, false, out var name)
            || !TryNormalize(command.Tagline, 500, false, out var tagline)
            || !TryNormalize(command.Definition, 8000, false, out var definition)
            || !TryNormalize(command.Story, 16000, false, out var story)
            || !TryNormalize(command.Vision, 8000, false, out var vision)
            || !TryNormalize(command.HomeHeroHeadline, 500, false, out var headline)
            || !TryNormalize(command.HomeHeroBody, 4000, false, out var body))
        {
            return false;
        }

        var blocks = new List<HomeBlockContentDto>(command.HomeBlocks.Count);
        foreach (var block in command.HomeBlocks)
        {
            if (!HomeBlockKinds.All.Contains(block.Kind, StringComparer.Ordinal)
                || block.DisplayOrder is < 0 or >= 1_000_000
                || !TryNormalize(block.Title, 500, false, out var title)
                || !TryNormalize(block.Description, 8000, false, out var description))
            {
                return false;
            }

            blocks.Add(block with { Title = title!, Description = description! });
        }

        var values = new List<CompanyValueContentDto>(command.Values.Count);
        foreach (var value in command.Values)
        {
            if (value.DisplayOrder is < 0 or >= 1_000_000
                || !TryNormalize(value.Title, 160, false, out var title)
                || !TryNormalize(value.Description, 4000, false, out var description))
            {
                return false;
            }

            values.Add(value with { Title = title!, Description = description! });
        }

        if (blocks.Select(block => block.Kind).Distinct(StringComparer.Ordinal).Count() != blocks.Count
            || blocks.Select(block => block.DisplayOrder).Distinct().Count() != blocks.Count
            || values.Select(value => value.DisplayOrder).Distinct().Count() != values.Count)
        {
            return false;
        }

        normalized = command with
        {
            Name = name!,
            Tagline = tagline!,
            Definition = definition!,
            Story = story!,
            Vision = vision,
            HomeHeroHeadline = headline,
            HomeHeroBody = body,
            HomeBlocks = blocks,
            Values = values,
        };
        return true;
    }

    internal static bool SiteIsPublicationComplete(SiteRevisionDto revision) =>
        !string.IsNullOrWhiteSpace(revision.Name)
        && !string.IsNullOrWhiteSpace(revision.Tagline)
        && !string.IsNullOrWhiteSpace(revision.Definition)
        && !string.IsNullOrWhiteSpace(revision.Story)
        && revision.HomeBlocks.Count == HomeBlockKinds.All.Count
        && revision.HomeBlocks.All(block =>
            !string.IsNullOrWhiteSpace(block.Title)
            && !string.IsNullOrWhiteSpace(block.Description))
        && HomeBlockKinds.All.All(kind =>
            revision.HomeBlocks.Count(block => block.Kind == kind) == 1);
}
