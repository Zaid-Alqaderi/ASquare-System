using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Cms.Application;
using A.Square.InternalSystem.Website.Cms.Application.Contracts;
using A.Square.InternalSystem.Website.Cms.Application.Ports;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.Website.Cms.Domain;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Cms.Infrastructure.Persistence;

/// <summary>
/// CMS persistence adapter. Revision and child-revision tables are INSERT-only
/// (PostgreSQL triggers forbid UPDATE/DELETE). Field mutations clone the active
/// draft into a new revision + children, then point the mutable root at the new draft.
/// </summary>
public sealed class WebsiteCmsStore(
    IInternalSystemDbSession dbContext,
    TimeProvider timeProvider,
    ICmsPublicationActorAccessor actorAccessor) : IWebsiteCmsStore
{
    private static readonly JsonSerializerOptions ValuesJsonOptions = new() { WriteIndented = false };

    public Task<CmsResult<CmsCompanyDraftDto>> GetOrCreateCompanyDraftAsync(
        CancellationToken cancellationToken) =>
        GetOrCreateCompanyAsync(cancellationToken);

    public async Task<CmsResult<CmsCompanyDraftDto>> UpdateCompanyFieldAsync(
        string field,
        string? value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var rootResult = await LoadCompanyRootAsync(draftRevisionId, expectedRowVersion, cancellationToken);
        if (!rootResult.Succeeded)
        {
            return CmsResult<CmsCompanyDraftDto>.Failure(rootResult.ErrorCode!, rootResult.ErrorDetail!, rootResult.Conflict);
        }

        var root = rootResult.Value!;
        var current = await dbContext.Set<CompanyProfileRevision>()
            .AsNoTracking()
            .SingleAsync(revision => revision.Id == draftRevisionId, cancellationToken);
        var currentValues = await LoadCompanyValuesAsync(draftRevisionId, cancellationToken);

        string name = current.Name;
        string tagline = current.Tagline;
        string definition = current.Definition;
        string story = current.Story;
        string? vision = current.Vision;

        switch (NormalizeField(field))
        {
            case "name":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsCompanyDraftDto>("Company name is required.");
                }

                name = value.Trim();
                break;
            case "tagline":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsCompanyDraftDto>("Company tagline is required.");
                }

                tagline = value.Trim();
                break;
            case "definition":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsCompanyDraftDto>("Company definition is required.");
                }

                definition = value.Trim();
                break;
            case "story":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsCompanyDraftDto>("Company story is required.");
                }

                story = value.Trim();
                break;
            case "vision":
                vision = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                break;
            default:
                return ValidationFailure<CmsCompanyDraftDto>($"Unsupported company field '{field}'.");
        }

        var now = timeProvider.GetUtcNow();
        var draft = new CompanyProfileRevision
        {
            Id = Guid.NewGuid(),
            CompanyProfileId = root.Id,
            SchemaVersion = current.SchemaVersion,
            ContentChecksum = Sha256Hex(name, tagline, definition, story, vision ?? string.Empty),
            Name = name,
            Tagline = tagline,
            Definition = definition,
            Story = story,
            Vision = vision,
            CreatedAt = now,
            CreatedByTenantId = actor.ActorTenantId,
            CreatedByObjectId = actor.ActorObjectId,
        };
        dbContext.Set<CompanyProfileRevision>().Add(draft);
        CloneCompanyValues(draft.Id, currentValues);

        root.ActiveDraftRevisionId = draft.Id;
        root.UpdatedAt = now;
        dbContext.TouchRowVersion(root);
        await WriteAuditAsync(
            "UpdateCompanyField",
            CmsSubjectKinds.CompanyProfile,
            root.Id,
            draft.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsCompanyDraftDto>.Success(await MapCompanyAsync(root, draft, cancellationToken));
    }

    public async Task<CmsResult<CmsCompanyDraftDto>> UpdateCompanyValueFieldAsync(
        Guid valueId,
        string field,
        string value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var rootResult = await LoadCompanyRootAsync(draftRevisionId, expectedRowVersion, cancellationToken);
        if (!rootResult.Succeeded)
        {
            return CmsResult<CmsCompanyDraftDto>.Failure(rootResult.ErrorCode!, rootResult.ErrorDetail!, rootResult.Conflict);
        }

        var root = rootResult.Value!;
        var current = await dbContext.Set<CompanyProfileRevision>()
            .AsNoTracking()
            .SingleAsync(revision => revision.Id == draftRevisionId, cancellationToken);
        var currentValues = await LoadCompanyValuesAsync(draftRevisionId, cancellationToken);
        var target = currentValues.SingleOrDefault(entity => entity.Id == valueId);
        if (target is null)
        {
            return NotFoundFailure<CmsCompanyDraftDto>("Company value was not found on the active draft.");
        }

        string title = target.Title;
        string description = target.Description;
        switch (NormalizeField(field))
        {
            case "title":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsCompanyDraftDto>("Company value title is required.");
                }

                title = value.Trim();
                break;
            case "description":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsCompanyDraftDto>("Company value description is required.");
                }

                description = value.Trim();
                break;
            default:
                return ValidationFailure<CmsCompanyDraftDto>($"Unsupported company value field '{field}'.");
        }

        var now = timeProvider.GetUtcNow();
        var draft = new CompanyProfileRevision
        {
            Id = Guid.NewGuid(),
            CompanyProfileId = root.Id,
            SchemaVersion = current.SchemaVersion,
            ContentChecksum = ComputeCompanyChecksum(current),
            Name = current.Name,
            Tagline = current.Tagline,
            Definition = current.Definition,
            Story = current.Story,
            Vision = current.Vision,
            CreatedAt = now,
            CreatedByTenantId = actor.ActorTenantId,
            CreatedByObjectId = actor.ActorObjectId,
        };
        dbContext.Set<CompanyProfileRevision>().Add(draft);
        foreach (var child in currentValues)
        {
            dbContext.Set<CompanyValueRevision>().Add(new CompanyValueRevision
            {
                Id = Guid.NewGuid(),
                CompanyProfileRevisionId = draft.Id,
                Title = child.Id == valueId ? title : child.Title,
                Description = child.Id == valueId ? description : child.Description,
                DisplayOrder = child.DisplayOrder,
            });
        }

        root.ActiveDraftRevisionId = draft.Id;
        root.UpdatedAt = now;
        dbContext.TouchRowVersion(root);
        await WriteAuditAsync(
            "UpdateCompanyValueField",
            CmsSubjectKinds.CompanyProfile,
            root.Id,
            draft.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsCompanyDraftDto>.Success(await MapCompanyAsync(root, draft, cancellationToken));
    }

    public async Task<CmsResult<CmsDraftEnvelope>> PublishCompanyAsync(
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var rootResult = await LoadCompanyRootAsync(draftRevisionId, expectedRowVersion, cancellationToken);
        if (!rootResult.Succeeded)
        {
            return CmsResult<CmsDraftEnvelope>.Failure(rootResult.ErrorCode!, rootResult.ErrorDetail!, rootResult.Conflict);
        }

        var root = rootResult.Value!;
        var revision = await dbContext.Set<CompanyProfileRevision>()
            .AsNoTracking()
            .SingleAsync(entity => entity.Id == draftRevisionId, cancellationToken);
        var values = await LoadCompanyValuesAsync(revision.Id, cancellationToken);

        var now = timeProvider.GetUtcNow();
        var publication = new CompanyProfilePublicationEvent
        {
            Id = Guid.NewGuid(),
            CompanyProfileId = root.Id,
            CompanyProfileRevisionId = revision.Id,
            ActorKind = PublicationActorKinds.Human,
            EntraTenantId = actor.ActorTenantId,
            ActorObjectId = actor.ActorObjectId,
            CorrelationId = actor.CorrelationId,
            PublishedAt = now,
        };
        dbContext.Set<CompanyProfilePublicationEvent>().Add(publication);

        root.Name = revision.Name;
        root.Tagline = revision.Tagline;
        root.Definition = revision.Definition;
        root.Story = revision.Story;
        root.Vision = revision.Vision;
        root.ValuesJson = JsonSerializer.Serialize(
            values.Select(value => new { value.Title, value.Description, value.DisplayOrder }),
            ValuesJsonOptions);
        root.IsPublished = true;
        root.PublishedRevisionId = revision.Id;
        root.PublishedEventId = publication.Id;
        root.ActiveDraftRevisionId = null;
        root.UpdatedAt = now;
        dbContext.TouchRowVersion(root);

        await WriteAuditAsync(
            "PublishCompany",
            CmsSubjectKinds.CompanyProfile,
            root.Id,
            revision.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsDraftEnvelope>.Success(new CmsDraftEnvelope(root.Id, revision.Id, root.RowVersion));
    }

    public Task<CmsResult<CmsHomeDraftDto>> GetOrCreateHomeDraftAsync(
        CancellationToken cancellationToken) =>
        GetOrCreateHomeAsync(cancellationToken);

    public async Task<CmsResult<CmsHomeDraftDto>> UpdateHomeFieldAsync(
        string field,
        string? value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var rootResult = await LoadHomeRootAsync(draftRevisionId, expectedRowVersion, cancellationToken);
        if (!rootResult.Succeeded)
        {
            return CmsResult<CmsHomeDraftDto>.Failure(rootResult.ErrorCode!, rootResult.ErrorDetail!, rootResult.Conflict);
        }

        var root = rootResult.Value!;
        var current = await dbContext.Set<HomePageContentRevision>()
            .AsNoTracking()
            .SingleAsync(revision => revision.Id == draftRevisionId, cancellationToken);
        var currentBlocks = await LoadHomeBlocksAsync(draftRevisionId, cancellationToken);

        string? heroHeadline = current.HeroHeadline;
        string? heroBody = current.HeroBody;
        switch (NormalizeField(field))
        {
            case "heroheadline":
                heroHeadline = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                break;
            case "herobody":
                heroBody = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                break;
            default:
                return ValidationFailure<CmsHomeDraftDto>($"Unsupported home field '{field}'.");
        }

        var now = timeProvider.GetUtcNow();
        var draft = new HomePageContentRevision
        {
            Id = Guid.NewGuid(),
            HomePageContentId = root.Id,
            SchemaVersion = current.SchemaVersion,
            ContentChecksum = Sha256Hex(heroHeadline ?? string.Empty, heroBody ?? string.Empty),
            HeroHeadline = heroHeadline,
            HeroBody = heroBody,
            CreatedAt = now,
            CreatedByTenantId = actor.ActorTenantId,
            CreatedByObjectId = actor.ActorObjectId,
        };
        dbContext.Set<HomePageContentRevision>().Add(draft);
        CloneHomeBlocks(draft.Id, currentBlocks);

        root.ActiveDraftRevisionId = draft.Id;
        root.UpdatedAt = now;
        dbContext.TouchRowVersion(root);
        await WriteAuditAsync(
            "UpdateHomeField",
            CmsSubjectKinds.HomePageContent,
            root.Id,
            draft.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsHomeDraftDto>.Success(await MapHomeAsync(root, draft, cancellationToken));
    }

    public async Task<CmsResult<CmsHomeDraftDto>> UpdateHomeBlockFieldAsync(
        string blockKind,
        string field,
        string value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var rootResult = await LoadHomeRootAsync(draftRevisionId, expectedRowVersion, cancellationToken);
        if (!rootResult.Succeeded)
        {
            return CmsResult<CmsHomeDraftDto>.Failure(rootResult.ErrorCode!, rootResult.ErrorDetail!, rootResult.Conflict);
        }

        var root = rootResult.Value!;
        var current = await dbContext.Set<HomePageContentRevision>()
            .AsNoTracking()
            .SingleAsync(revision => revision.Id == draftRevisionId, cancellationToken);
        var currentBlocks = await LoadHomeBlocksAsync(draftRevisionId, cancellationToken);
        var target = currentBlocks.SingleOrDefault(block => block.BlockKind == blockKind);
        if (target is null)
        {
            return NotFoundFailure<CmsHomeDraftDto>($"Home block '{blockKind}' was not found on the active draft.");
        }

        string title = target.Title;
        string description = target.Description;
        switch (NormalizeField(field))
        {
            case "title":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsHomeDraftDto>("Home block title is required.");
                }

                title = value.Trim();
                break;
            case "description":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsHomeDraftDto>("Home block description is required.");
                }

                description = value.Trim();
                break;
            default:
                return ValidationFailure<CmsHomeDraftDto>($"Unsupported home block field '{field}'.");
        }

        var now = timeProvider.GetUtcNow();
        var draft = new HomePageContentRevision
        {
            Id = Guid.NewGuid(),
            HomePageContentId = root.Id,
            SchemaVersion = current.SchemaVersion,
            ContentChecksum = Sha256Hex(current.HeroHeadline ?? string.Empty, current.HeroBody ?? string.Empty),
            HeroHeadline = current.HeroHeadline,
            HeroBody = current.HeroBody,
            CreatedAt = now,
            CreatedByTenantId = actor.ActorTenantId,
            CreatedByObjectId = actor.ActorObjectId,
        };
        dbContext.Set<HomePageContentRevision>().Add(draft);
        foreach (var block in currentBlocks)
        {
            dbContext.Set<HomeContentBlockRevision>().Add(new HomeContentBlockRevision
            {
                Id = Guid.NewGuid(),
                HomePageContentRevisionId = draft.Id,
                BlockKind = block.BlockKind,
                Title = block.BlockKind == blockKind ? title : block.Title,
                Description = block.BlockKind == blockKind ? description : block.Description,
                DisplayOrder = block.DisplayOrder,
            });
        }

        root.ActiveDraftRevisionId = draft.Id;
        root.UpdatedAt = now;
        dbContext.TouchRowVersion(root);
        await WriteAuditAsync(
            "UpdateHomeBlockField",
            CmsSubjectKinds.HomePageContent,
            root.Id,
            draft.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsHomeDraftDto>.Success(await MapHomeAsync(root, draft, cancellationToken));
    }

    public async Task<CmsResult<CmsDraftEnvelope>> PublishHomeAsync(
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var rootResult = await LoadHomeRootAsync(draftRevisionId, expectedRowVersion, cancellationToken);
        if (!rootResult.Succeeded)
        {
            return CmsResult<CmsDraftEnvelope>.Failure(rootResult.ErrorCode!, rootResult.ErrorDetail!, rootResult.Conflict);
        }

        var root = rootResult.Value!;
        var revision = await dbContext.Set<HomePageContentRevision>()
            .AsNoTracking()
            .SingleAsync(entity => entity.Id == draftRevisionId, cancellationToken);

        var now = timeProvider.GetUtcNow();
        var publication = new HomePagePublicationEvent
        {
            Id = Guid.NewGuid(),
            HomePageContentId = root.Id,
            HomePageContentRevisionId = revision.Id,
            ActorKind = PublicationActorKinds.Human,
            EntraTenantId = actor.ActorTenantId,
            ActorObjectId = actor.ActorObjectId,
            CorrelationId = actor.CorrelationId,
            PublishedAt = now,
        };
        dbContext.Set<HomePagePublicationEvent>().Add(publication);
        root.PublishedRevisionId = revision.Id;
        root.PublishedEventId = publication.Id;
        root.ActiveDraftRevisionId = null;
        root.UpdatedAt = now;
        dbContext.TouchRowVersion(root);
        await WriteAuditAsync(
            "PublishHome",
            CmsSubjectKinds.HomePageContent,
            root.Id,
            revision.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsDraftEnvelope>.Success(new CmsDraftEnvelope(root.Id, revision.Id, root.RowVersion));
    }

    public Task<CmsResult<CmsContactDraftDto>> GetOrCreateContactDraftAsync(
        CancellationToken cancellationToken) =>
        GetOrCreateContactAsync(cancellationToken);

    public async Task<CmsResult<CmsContactDraftDto>> UpdateContactSectionFieldAsync(
        string sectionKind,
        string field,
        string? value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var rootResult = await LoadContactRootAsync(draftRevisionId, expectedRowVersion, cancellationToken);
        if (!rootResult.Succeeded)
        {
            return CmsResult<CmsContactDraftDto>.Failure(rootResult.ErrorCode!, rootResult.ErrorDetail!, rootResult.Conflict);
        }

        var root = rootResult.Value!;
        var current = await dbContext.Set<ContactPageContentRevision>()
            .AsNoTracking()
            .SingleAsync(revision => revision.Id == draftRevisionId, cancellationToken);
        var currentSections = await LoadContactSectionsAsync(draftRevisionId, cancellationToken);
        var target = currentSections.SingleOrDefault(section => section.SectionKind == sectionKind);
        if (target is null)
        {
            return NotFoundFailure<CmsContactDraftDto>($"Contact section '{sectionKind}' was not found on the active draft.");
        }

        string badge = target.Badge;
        string title = target.Title;
        string subtitle = target.Subtitle;
        string? ctaLabel = target.CtaLabel;
        string? bookingTitle = target.BookingTitle;
        string? bookingDescription = target.BookingDescription;

        switch (NormalizeField(field))
        {
            case "badge":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsContactDraftDto>("Contact section badge is required.");
                }

                badge = value.Trim();
                break;
            case "title":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsContactDraftDto>("Contact section title is required.");
                }

                title = value.Trim();
                break;
            case "subtitle":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsContactDraftDto>("Contact section subtitle is required.");
                }

                subtitle = value.Trim();
                break;
            case "ctalabel":
                ctaLabel = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                break;
            case "bookingtitle":
                bookingTitle = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                break;
            case "bookingdescription":
                bookingDescription = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                break;
            default:
                return ValidationFailure<CmsContactDraftDto>($"Unsupported contact section field '{field}'.");
        }

        var now = timeProvider.GetUtcNow();
        var draft = new ContactPageContentRevision
        {
            Id = Guid.NewGuid(),
            ContactPageContentId = root.Id,
            SchemaVersion = current.SchemaVersion,
            ContentChecksum = Sha256Hex(draftRevisionId.ToString("D"), sectionKind, field),
            CreatedAt = now,
            CreatedByTenantId = actor.ActorTenantId,
            CreatedByObjectId = actor.ActorObjectId,
        };
        dbContext.Set<ContactPageContentRevision>().Add(draft);
        foreach (var section in currentSections)
        {
            var isTarget = section.SectionKind == sectionKind;
            dbContext.Set<ContactPageSectionRevision>().Add(new ContactPageSectionRevision
            {
                Id = Guid.NewGuid(),
                ContactPageContentRevisionId = draft.Id,
                SectionKind = section.SectionKind,
                Badge = isTarget ? badge : section.Badge,
                Title = isTarget ? title : section.Title,
                Subtitle = isTarget ? subtitle : section.Subtitle,
                CtaLabel = isTarget ? ctaLabel : section.CtaLabel,
                BookingTitle = isTarget ? bookingTitle : section.BookingTitle,
                BookingDescription = isTarget ? bookingDescription : section.BookingDescription,
                DisplayOrder = section.DisplayOrder,
            });
        }

        root.ActiveDraftRevisionId = draft.Id;
        root.UpdatedAt = now;
        dbContext.TouchRowVersion(root);
        await WriteAuditAsync(
            "UpdateContactSectionField",
            CmsSubjectKinds.ContactPageContent,
            root.Id,
            draft.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsContactDraftDto>.Success(await MapContactAsync(root, draft, cancellationToken));
    }

    public async Task<CmsResult<CmsDraftEnvelope>> PublishContactAsync(
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var rootResult = await LoadContactRootAsync(draftRevisionId, expectedRowVersion, cancellationToken);
        if (!rootResult.Succeeded)
        {
            return CmsResult<CmsDraftEnvelope>.Failure(rootResult.ErrorCode!, rootResult.ErrorDetail!, rootResult.Conflict);
        }

        var root = rootResult.Value!;
        var revision = await dbContext.Set<ContactPageContentRevision>()
            .AsNoTracking()
            .SingleAsync(entity => entity.Id == draftRevisionId, cancellationToken);

        var now = timeProvider.GetUtcNow();
        var publication = new ContactPagePublicationEvent
        {
            Id = Guid.NewGuid(),
            ContactPageContentId = root.Id,
            ContactPageContentRevisionId = revision.Id,
            ActorKind = PublicationActorKinds.Human,
            EntraTenantId = actor.ActorTenantId,
            ActorObjectId = actor.ActorObjectId,
            CorrelationId = actor.CorrelationId,
            PublishedAt = now,
        };
        dbContext.Set<ContactPagePublicationEvent>().Add(publication);
        root.PublishedRevisionId = revision.Id;
        root.PublishedEventId = publication.Id;
        root.ActiveDraftRevisionId = null;
        root.UpdatedAt = now;
        dbContext.TouchRowVersion(root);
        await WriteAuditAsync(
            "PublishContact",
            CmsSubjectKinds.ContactPageContent,
            root.Id,
            revision.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsDraftEnvelope>.Success(new CmsDraftEnvelope(root.Id, revision.Id, root.RowVersion));
    }

    public async Task<CmsResult<IReadOnlyList<CmsContactChannelListItemDto>>> ListContactChannelsAsync(
        CancellationToken cancellationToken)
    {
        IReadOnlyList<CmsContactChannelListItemDto> channels = await dbContext.Set<ContactChannel>()
            .AsNoTracking()
            .Where(channel => !channel.IsArchived)
            .OrderBy(channel => channel.DisplayOrder)
            .ThenBy(channel => channel.Id)
            .Select(channel => new CmsContactChannelListItemDto(
                channel.Id,
                channel.ChannelType,
                channel.Label,
                channel.Value,
                channel.Url,
                channel.CanonicalChannelKey,
                channel.DisplayOrder,
                channel.IsPublished,
                channel.ActiveDraftRevisionId != null,
                channel.RowVersion))
            .ToListAsync(cancellationToken);
        return CmsResult<IReadOnlyList<CmsContactChannelListItemDto>>.Success(channels);
    }

    public async Task<CmsResult<CmsContactChannelDraftDto>> GetOrCreateContactChannelDraftAsync(
        Guid channelId,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var channel = await dbContext.Set<ContactChannel>()
            .SingleOrDefaultAsync(entity => entity.Id == channelId && !entity.IsArchived, cancellationToken);
        if (channel is null)
        {
            return NotFoundFailure<CmsContactChannelDraftDto>("Contact channel was not found.");
        }

        if (channel.ActiveDraftRevisionId is Guid existingDraftId)
        {
            var existing = await dbContext.Set<ContactChannelRevision>()
                .AsNoTracking()
                .SingleAsync(revision => revision.Id == existingDraftId, cancellationToken);
            await WriteAuditAsync(
                "GetOrCreateContactChannelDraft",
                CmsSubjectKinds.ContactChannel,
                channel.Id,
                existing.Id,
                CmsAuthorizationResults.Succeeded,
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            return CmsResult<CmsContactChannelDraftDto>.Success(MapChannel(channel, existing));
        }

        if (channel.PublishedRevisionId is null)
        {
            return NotFoundFailure<CmsContactChannelDraftDto>("Contact channel has no published revision to draft from.");
        }

        var published = await dbContext.Set<ContactChannelRevision>()
            .AsNoTracking()
            .SingleAsync(revision => revision.Id == channel.PublishedRevisionId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var draft = new ContactChannelRevision
        {
            Id = Guid.NewGuid(),
            ContactChannelId = channel.Id,
            SchemaVersion = published.SchemaVersion,
            ContentChecksum = published.ContentChecksum,
            ChannelType = published.ChannelType,
            Label = published.Label,
            Value = published.Value,
            Url = published.Url,
            CreatedAt = now,
            CreatedByTenantId = actor.ActorTenantId,
            CreatedByObjectId = actor.ActorObjectId,
        };
        dbContext.Set<ContactChannelRevision>().Add(draft);
        channel.ActiveDraftRevisionId = draft.Id;
        channel.UpdatedAt = now;
        dbContext.TouchRowVersion(channel);
        await WriteAuditAsync(
            "GetOrCreateContactChannelDraft",
            CmsSubjectKinds.ContactChannel,
            channel.Id,
            draft.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsContactChannelDraftDto>.Success(MapChannel(channel, draft));
    }

    public async Task<CmsResult<CmsContactChannelDraftDto>> UpdateContactChannelFieldAsync(
        Guid channelId,
        string field,
        string? value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var channel = await dbContext.Set<ContactChannel>()
            .SingleOrDefaultAsync(entity => entity.Id == channelId && !entity.IsArchived, cancellationToken);
        if (channel is null)
        {
            return NotFoundFailure<CmsContactChannelDraftDto>("Contact channel was not found.");
        }

        if (channel.RowVersion != expectedRowVersion || channel.ActiveDraftRevisionId != draftRevisionId)
        {
            return ConflictFailure<CmsContactChannelDraftDto>(channel.Id, channel.ActiveDraftRevisionId, channel.RowVersion);
        }

        var current = await dbContext.Set<ContactChannelRevision>()
            .AsNoTracking()
            .SingleAsync(entity => entity.Id == draftRevisionId, cancellationToken);

        string label = current.Label;
        string channelValue = current.Value;
        string? url = current.Url;
        switch (NormalizeField(field))
        {
            case "label":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsContactChannelDraftDto>("Contact channel label is required.");
                }

                label = value.Trim();
                break;
            case "value":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsContactChannelDraftDto>("Contact channel value is required.");
                }

                channelValue = value.Trim();
                break;
            case "url":
                url = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                break;
            default:
                return ValidationFailure<CmsContactChannelDraftDto>($"Unsupported contact channel field '{field}'.");
        }

        var now = timeProvider.GetUtcNow();
        var draft = new ContactChannelRevision
        {
            Id = Guid.NewGuid(),
            ContactChannelId = channel.Id,
            SchemaVersion = current.SchemaVersion,
            ContentChecksum = Sha256Hex(current.ChannelType, label, channelValue, url ?? string.Empty),
            ChannelType = current.ChannelType,
            Label = label,
            Value = channelValue,
            Url = url,
            CreatedAt = now,
            CreatedByTenantId = actor.ActorTenantId,
            CreatedByObjectId = actor.ActorObjectId,
        };
        dbContext.Set<ContactChannelRevision>().Add(draft);
        channel.ActiveDraftRevisionId = draft.Id;
        channel.UpdatedAt = now;
        dbContext.TouchRowVersion(channel);
        await WriteAuditAsync(
            "UpdateContactChannelField",
            CmsSubjectKinds.ContactChannel,
            channel.Id,
            draft.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsContactChannelDraftDto>.Success(MapChannel(channel, draft));
    }

    public async Task<CmsResult<CmsDraftEnvelope>> PublishContactChannelAsync(
        Guid channelId,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var channel = await dbContext.Set<ContactChannel>()
            .SingleOrDefaultAsync(entity => entity.Id == channelId && !entity.IsArchived, cancellationToken);
        if (channel is null)
        {
            return NotFoundFailure<CmsDraftEnvelope>("Contact channel was not found.");
        }

        if (channel.RowVersion != expectedRowVersion || channel.ActiveDraftRevisionId != draftRevisionId)
        {
            return ConflictFailure<CmsDraftEnvelope>(channel.Id, channel.ActiveDraftRevisionId, channel.RowVersion);
        }

        var revision = await dbContext.Set<ContactChannelRevision>()
            .AsNoTracking()
            .SingleAsync(entity => entity.Id == draftRevisionId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var publication = new ContactChannelPublicationEvent
        {
            Id = Guid.NewGuid(),
            ContactChannelId = channel.Id,
            ContactChannelRevisionId = revision.Id,
            ActorKind = PublicationActorKinds.Human,
            EntraTenantId = actor.ActorTenantId,
            ActorObjectId = actor.ActorObjectId,
            CorrelationId = actor.CorrelationId,
            PublishedAt = now,
        };
        dbContext.Set<ContactChannelPublicationEvent>().Add(publication);
        channel.ChannelType = revision.ChannelType;
        channel.Label = revision.Label;
        channel.Value = revision.Value;
        channel.Url = revision.Url;
        channel.IsPublished = true;
        channel.PublishedRevisionId = revision.Id;
        channel.PublishedEventId = publication.Id;
        channel.ActiveDraftRevisionId = null;
        channel.UpdatedAt = now;
        dbContext.TouchRowVersion(channel);
        await WriteAuditAsync(
            "PublishContactChannel",
            CmsSubjectKinds.ContactChannel,
            channel.Id,
            revision.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsDraftEnvelope>.Success(new CmsDraftEnvelope(channel.Id, revision.Id, channel.RowVersion));
    }

    public async Task<CmsResult<CmsDepartmentDraftDto>> GetOrCreateDepartmentDraftAsync(
        string publicRouteKey,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var department = await FindDepartmentAsync(publicRouteKey, cancellationToken);
        if (department is null)
        {
            return NotFoundFailure<CmsDepartmentDraftDto>("Department was not found.");
        }

        if (department.ActiveDraftRevisionId is Guid existingDraftId)
        {
            var existing = await dbContext.Set<DepartmentRevision>()
                .AsNoTracking()
                .SingleAsync(revision => revision.Id == existingDraftId, cancellationToken);
            await WriteAuditAsync(
                "GetOrCreateDepartmentDraft",
                CmsSubjectKinds.DepartmentPageContent,
                department.Id,
                existing.Id,
                CmsAuthorizationResults.Succeeded,
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            return CmsResult<CmsDepartmentDraftDto>.Success(await MapDepartmentAsync(department, existing, cancellationToken));
        }

        if (department.PublishedRevisionId is null)
        {
            return NotFoundFailure<CmsDepartmentDraftDto>("Department has no published revision to draft from.");
        }

        var published = await dbContext.Set<DepartmentRevision>()
            .AsNoTracking()
            .SingleAsync(revision => revision.Id == department.PublishedRevisionId, cancellationToken);
        var publishedFeatures = await LoadDepartmentFeaturesAsync(published.Id, cancellationToken);

        var now = timeProvider.GetUtcNow();
        var draft = new DepartmentRevision
        {
            Id = Guid.NewGuid(),
            DepartmentId = department.Id,
            SchemaVersion = published.SchemaVersion,
            ContentChecksum = published.ContentChecksum,
            Name = published.Name,
            Summary = published.Summary,
            Description = published.Description,
            Tagline = published.Tagline,
            ShortDescription = published.ShortDescription,
            ListingTitle = published.ListingTitle,
            ListingBody = published.ListingBody,
            LeadershipParagraph = published.LeadershipParagraph,
            CreatedAt = now,
            CreatedByTenantId = actor.ActorTenantId,
            CreatedByObjectId = actor.ActorObjectId,
        };
        dbContext.Set<DepartmentRevision>().Add(draft);
        CloneDepartmentFeatures(draft.Id, publishedFeatures);

        department.ActiveDraftRevisionId = draft.Id;
        department.UpdatedAt = now;
        dbContext.TouchRowVersion(department);
        await WriteAuditAsync(
            "GetOrCreateDepartmentDraft",
            CmsSubjectKinds.DepartmentPageContent,
            department.Id,
            draft.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsDepartmentDraftDto>.Success(await MapDepartmentAsync(department, draft, cancellationToken));
    }

    public async Task<CmsResult<CmsDepartmentDraftDto>> UpdateDepartmentFieldAsync(
        string publicRouteKey,
        string field,
        string? value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var department = await FindDepartmentAsync(publicRouteKey, cancellationToken);
        if (department is null)
        {
            return NotFoundFailure<CmsDepartmentDraftDto>("Department was not found.");
        }

        if (department.RowVersion != expectedRowVersion || department.ActiveDraftRevisionId != draftRevisionId)
        {
            return ConflictFailure<CmsDepartmentDraftDto>(
                department.Id,
                department.ActiveDraftRevisionId,
                department.RowVersion);
        }

        var current = await dbContext.Set<DepartmentRevision>()
            .AsNoTracking()
            .SingleAsync(entity => entity.Id == draftRevisionId, cancellationToken);
        var currentFeatures = await LoadDepartmentFeaturesAsync(draftRevisionId, cancellationToken);

        string name = current.Name;
        string summary = current.Summary;
        string description = current.Description;
        string tagline = current.Tagline;
        string? shortDescription = current.ShortDescription;
        string? listingTitle = current.ListingTitle;
        string? listingBody = current.ListingBody;
        string? leadershipParagraph = current.LeadershipParagraph;

        switch (NormalizeField(field))
        {
            case "name":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsDepartmentDraftDto>("Department name is required.");
                }

                name = value.Trim();
                break;
            case "summary":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsDepartmentDraftDto>("Department summary is required.");
                }

                summary = value.Trim();
                break;
            case "description":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsDepartmentDraftDto>("Department description is required.");
                }

                description = value.Trim();
                break;
            case "tagline":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsDepartmentDraftDto>("Department tagline is required.");
                }

                tagline = value.Trim();
                break;
            case "shortdescription":
                shortDescription = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                break;
            case "listingtitle":
                listingTitle = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                break;
            case "listingbody":
                listingBody = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                break;
            case "leadershipparagraph":
                leadershipParagraph = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                break;
            default:
                return ValidationFailure<CmsDepartmentDraftDto>($"Unsupported department field '{field}'.");
        }

        var now = timeProvider.GetUtcNow();
        var draft = new DepartmentRevision
        {
            Id = Guid.NewGuid(),
            DepartmentId = department.Id,
            SchemaVersion = current.SchemaVersion,
            ContentChecksum = Sha256Hex(name, summary, description, tagline),
            Name = name,
            Summary = summary,
            Description = description,
            Tagline = tagline,
            ShortDescription = shortDescription,
            ListingTitle = listingTitle,
            ListingBody = listingBody,
            LeadershipParagraph = leadershipParagraph,
            CreatedAt = now,
            CreatedByTenantId = actor.ActorTenantId,
            CreatedByObjectId = actor.ActorObjectId,
        };
        dbContext.Set<DepartmentRevision>().Add(draft);
        CloneDepartmentFeatures(draft.Id, currentFeatures);

        department.ActiveDraftRevisionId = draft.Id;
        department.UpdatedAt = now;
        dbContext.TouchRowVersion(department);
        await WriteAuditAsync(
            "UpdateDepartmentField",
            CmsSubjectKinds.DepartmentPageContent,
            department.Id,
            draft.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsDepartmentDraftDto>.Success(await MapDepartmentAsync(department, draft, cancellationToken));
    }

    public async Task<CmsResult<CmsDepartmentDraftDto>> UpdateDepartmentFeatureFieldAsync(
        string publicRouteKey,
        Guid featureId,
        string field,
        string? value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var department = await FindDepartmentAsync(publicRouteKey, cancellationToken);
        if (department is null)
        {
            return NotFoundFailure<CmsDepartmentDraftDto>("Department was not found.");
        }

        if (department.RowVersion != expectedRowVersion || department.ActiveDraftRevisionId != draftRevisionId)
        {
            return ConflictFailure<CmsDepartmentDraftDto>(
                department.Id,
                department.ActiveDraftRevisionId,
                department.RowVersion);
        }

        var current = await dbContext.Set<DepartmentRevision>()
            .AsNoTracking()
            .SingleAsync(entity => entity.Id == draftRevisionId, cancellationToken);
        var currentFeatures = await LoadDepartmentFeaturesAsync(draftRevisionId, cancellationToken);
        var target = currentFeatures.SingleOrDefault(feature => feature.Id == featureId);
        if (target is null)
        {
            return NotFoundFailure<CmsDepartmentDraftDto>("Department feature was not found on the active draft.");
        }

        string title = target.Title;
        string? description = target.Description;
        switch (NormalizeField(field))
        {
            case "title":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return ValidationFailure<CmsDepartmentDraftDto>("Department feature title is required.");
                }

                title = value.Trim();
                break;
            case "description":
                description = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                break;
            default:
                return ValidationFailure<CmsDepartmentDraftDto>($"Unsupported department feature field '{field}'.");
        }

        var now = timeProvider.GetUtcNow();
        var draft = new DepartmentRevision
        {
            Id = Guid.NewGuid(),
            DepartmentId = department.Id,
            SchemaVersion = current.SchemaVersion,
            ContentChecksum = Sha256Hex(current.Name, current.Summary, current.Description, current.Tagline),
            Name = current.Name,
            Summary = current.Summary,
            Description = current.Description,
            Tagline = current.Tagline,
            ShortDescription = current.ShortDescription,
            ListingTitle = current.ListingTitle,
            ListingBody = current.ListingBody,
            LeadershipParagraph = current.LeadershipParagraph,
            CreatedAt = now,
            CreatedByTenantId = actor.ActorTenantId,
            CreatedByObjectId = actor.ActorObjectId,
        };
        dbContext.Set<DepartmentRevision>().Add(draft);
        foreach (var feature in currentFeatures)
        {
            dbContext.Set<DepartmentFeatureRevision>().Add(new DepartmentFeatureRevision
            {
                Id = Guid.NewGuid(),
                DepartmentRevisionId = draft.Id,
                Title = feature.Id == featureId ? title : feature.Title,
                Description = feature.Id == featureId ? description : feature.Description,
                DisplayOrder = feature.DisplayOrder,
            });
        }

        department.ActiveDraftRevisionId = draft.Id;
        department.UpdatedAt = now;
        dbContext.TouchRowVersion(department);
        await WriteAuditAsync(
            "UpdateDepartmentFeatureField",
            CmsSubjectKinds.DepartmentPageContent,
            department.Id,
            draft.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsDepartmentDraftDto>.Success(await MapDepartmentAsync(department, draft, cancellationToken));
    }

    public async Task<CmsResult<CmsDraftEnvelope>> PublishDepartmentAsync(
        string publicRouteKey,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var department = await FindDepartmentAsync(publicRouteKey, cancellationToken);
        if (department is null)
        {
            return NotFoundFailure<CmsDraftEnvelope>("Department was not found.");
        }

        if (department.RowVersion != expectedRowVersion || department.ActiveDraftRevisionId != draftRevisionId)
        {
            return ConflictFailure<CmsDraftEnvelope>(
                department.Id,
                department.ActiveDraftRevisionId,
                department.RowVersion);
        }

        var revision = await dbContext.Set<DepartmentRevision>()
            .AsNoTracking()
            .SingleAsync(entity => entity.Id == draftRevisionId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var publication = new DepartmentPublicationEvent
        {
            Id = Guid.NewGuid(),
            DepartmentId = department.Id,
            DepartmentRevisionId = revision.Id,
            ActorKind = PublicationActorKinds.Human,
            EntraTenantId = actor.ActorTenantId,
            ActorObjectId = actor.ActorObjectId,
            CorrelationId = actor.CorrelationId,
            PublishedAt = now,
        };
        dbContext.Set<DepartmentPublicationEvent>().Add(publication);
        department.Name = revision.Name;
        department.Summary = revision.Summary;
        department.Description = revision.Description;
        department.IsPublished = true;
        department.PublishedRevisionId = revision.Id;
        department.PublishedEventId = publication.Id;
        department.ActiveDraftRevisionId = null;
        department.UpdatedAt = now;
        dbContext.TouchRowVersion(department);
        await WriteAuditAsync(
            "PublishDepartment",
            CmsSubjectKinds.DepartmentPageContent,
            department.Id,
            revision.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsDraftEnvelope>.Success(new CmsDraftEnvelope(department.Id, revision.Id, department.RowVersion));
    }

    private async Task<CmsResult<CmsCompanyDraftDto>> GetOrCreateCompanyAsync(
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var root = await dbContext.Set<CompanyProfile>()
            .SingleOrDefaultAsync(entity => !entity.IsArchived, cancellationToken);
        if (root is null)
        {
            return NotFoundFailure<CmsCompanyDraftDto>("Company profile was not found.");
        }

        if (root.ActiveDraftRevisionId is Guid existingDraftId)
        {
            var existing = await dbContext.Set<CompanyProfileRevision>()
                .AsNoTracking()
                .SingleAsync(revision => revision.Id == existingDraftId, cancellationToken);
            await WriteAuditAsync(
                "GetOrCreateCompanyDraft",
                CmsSubjectKinds.CompanyProfile,
                root.Id,
                existing.Id,
                CmsAuthorizationResults.Succeeded,
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            return CmsResult<CmsCompanyDraftDto>.Success(await MapCompanyAsync(root, existing, cancellationToken));
        }

        if (root.PublishedRevisionId is null)
        {
            return NotFoundFailure<CmsCompanyDraftDto>("Company profile has no published revision to draft from.");
        }

        var published = await dbContext.Set<CompanyProfileRevision>()
            .AsNoTracking()
            .SingleAsync(revision => revision.Id == root.PublishedRevisionId, cancellationToken);
        var publishedValues = await LoadCompanyValuesAsync(published.Id, cancellationToken);

        var now = timeProvider.GetUtcNow();
        var draft = new CompanyProfileRevision
        {
            Id = Guid.NewGuid(),
            CompanyProfileId = root.Id,
            SchemaVersion = published.SchemaVersion,
            ContentChecksum = published.ContentChecksum,
            Name = published.Name,
            Tagline = published.Tagline,
            Definition = published.Definition,
            Story = published.Story,
            Vision = published.Vision,
            CreatedAt = now,
            CreatedByTenantId = actor.ActorTenantId,
            CreatedByObjectId = actor.ActorObjectId,
        };
        dbContext.Set<CompanyProfileRevision>().Add(draft);
        CloneCompanyValues(draft.Id, publishedValues);

        root.ActiveDraftRevisionId = draft.Id;
        root.UpdatedAt = now;
        dbContext.TouchRowVersion(root);
        await WriteAuditAsync(
            "GetOrCreateCompanyDraft",
            CmsSubjectKinds.CompanyProfile,
            root.Id,
            draft.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsCompanyDraftDto>.Success(await MapCompanyAsync(root, draft, cancellationToken));
    }

    private async Task<CmsResult<CmsHomeDraftDto>> GetOrCreateHomeAsync(
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var root = await dbContext.Set<HomePageContent>()
            .SingleOrDefaultAsync(entity => !entity.IsArchived, cancellationToken);
        if (root is null)
        {
            return NotFoundFailure<CmsHomeDraftDto>("Home page content was not found.");
        }

        if (root.ActiveDraftRevisionId is Guid existingDraftId)
        {
            var existing = await dbContext.Set<HomePageContentRevision>()
                .AsNoTracking()
                .SingleAsync(revision => revision.Id == existingDraftId, cancellationToken);
            await WriteAuditAsync(
                "GetOrCreateHomeDraft",
                CmsSubjectKinds.HomePageContent,
                root.Id,
                existing.Id,
                CmsAuthorizationResults.Succeeded,
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            return CmsResult<CmsHomeDraftDto>.Success(await MapHomeAsync(root, existing, cancellationToken));
        }

        if (root.PublishedRevisionId is null)
        {
            return NotFoundFailure<CmsHomeDraftDto>("Home page has no published revision to draft from.");
        }

        var published = await dbContext.Set<HomePageContentRevision>()
            .AsNoTracking()
            .SingleAsync(revision => revision.Id == root.PublishedRevisionId, cancellationToken);
        var publishedBlocks = await LoadHomeBlocksAsync(published.Id, cancellationToken);

        var now = timeProvider.GetUtcNow();
        var draft = new HomePageContentRevision
        {
            Id = Guid.NewGuid(),
            HomePageContentId = root.Id,
            SchemaVersion = published.SchemaVersion,
            ContentChecksum = published.ContentChecksum,
            HeroHeadline = published.HeroHeadline,
            HeroBody = published.HeroBody,
            CreatedAt = now,
            CreatedByTenantId = actor.ActorTenantId,
            CreatedByObjectId = actor.ActorObjectId,
        };
        dbContext.Set<HomePageContentRevision>().Add(draft);
        CloneHomeBlocks(draft.Id, publishedBlocks);

        root.ActiveDraftRevisionId = draft.Id;
        root.UpdatedAt = now;
        dbContext.TouchRowVersion(root);
        await WriteAuditAsync(
            "GetOrCreateHomeDraft",
            CmsSubjectKinds.HomePageContent,
            root.Id,
            draft.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsHomeDraftDto>.Success(await MapHomeAsync(root, draft, cancellationToken));
    }

    private async Task<CmsResult<CmsContactDraftDto>> GetOrCreateContactAsync(
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        var root = await dbContext.Set<ContactPageContent>()
            .SingleOrDefaultAsync(entity => !entity.IsArchived, cancellationToken);
        if (root is null)
        {
            return NotFoundFailure<CmsContactDraftDto>("Contact page content was not found.");
        }

        if (root.ActiveDraftRevisionId is Guid existingDraftId)
        {
            var existing = await dbContext.Set<ContactPageContentRevision>()
                .AsNoTracking()
                .SingleAsync(revision => revision.Id == existingDraftId, cancellationToken);
            await WriteAuditAsync(
                "GetOrCreateContactDraft",
                CmsSubjectKinds.ContactPageContent,
                root.Id,
                existing.Id,
                CmsAuthorizationResults.Succeeded,
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            return CmsResult<CmsContactDraftDto>.Success(await MapContactAsync(root, existing, cancellationToken));
        }

        if (root.PublishedRevisionId is null)
        {
            return NotFoundFailure<CmsContactDraftDto>("Contact page has no published revision to draft from.");
        }

        var published = await dbContext.Set<ContactPageContentRevision>()
            .AsNoTracking()
            .SingleAsync(revision => revision.Id == root.PublishedRevisionId, cancellationToken);
        var publishedSections = await LoadContactSectionsAsync(published.Id, cancellationToken);

        var now = timeProvider.GetUtcNow();
        var draft = new ContactPageContentRevision
        {
            Id = Guid.NewGuid(),
            ContactPageContentId = root.Id,
            SchemaVersion = published.SchemaVersion,
            ContentChecksum = published.ContentChecksum,
            CreatedAt = now,
            CreatedByTenantId = actor.ActorTenantId,
            CreatedByObjectId = actor.ActorObjectId,
        };
        dbContext.Set<ContactPageContentRevision>().Add(draft);
        foreach (var section in publishedSections)
        {
            dbContext.Set<ContactPageSectionRevision>().Add(new ContactPageSectionRevision
            {
                Id = Guid.NewGuid(),
                ContactPageContentRevisionId = draft.Id,
                SectionKind = section.SectionKind,
                Badge = section.Badge,
                Title = section.Title,
                Subtitle = section.Subtitle,
                CtaLabel = section.CtaLabel,
                BookingTitle = section.BookingTitle,
                BookingDescription = section.BookingDescription,
                DisplayOrder = section.DisplayOrder,
            });
        }

        root.ActiveDraftRevisionId = draft.Id;
        root.UpdatedAt = now;
        dbContext.TouchRowVersion(root);
        await WriteAuditAsync(
            "GetOrCreateContactDraft",
            CmsSubjectKinds.ContactPageContent,
            root.Id,
            draft.Id,
            CmsAuthorizationResults.Succeeded,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return CmsResult<CmsContactDraftDto>.Success(await MapContactAsync(root, draft, cancellationToken));
    }

    private async Task<CmsResult<CompanyProfile>> LoadCompanyRootAsync(
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var root = await dbContext.Set<CompanyProfile>()
            .SingleOrDefaultAsync(entity => !entity.IsArchived, cancellationToken);
        if (root is null)
        {
            return NotFoundFailure<CompanyProfile>("Company profile was not found.");
        }

        if (root.RowVersion != expectedRowVersion || root.ActiveDraftRevisionId != draftRevisionId)
        {
            return ConflictFailure<CompanyProfile>(root.Id, root.ActiveDraftRevisionId, root.RowVersion);
        }

        return CmsResult<CompanyProfile>.Success(root);
    }

    private async Task<CmsResult<HomePageContent>> LoadHomeRootAsync(
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var root = await dbContext.Set<HomePageContent>()
            .SingleOrDefaultAsync(entity => !entity.IsArchived, cancellationToken);
        if (root is null)
        {
            return NotFoundFailure<HomePageContent>("Home page content was not found.");
        }

        if (root.RowVersion != expectedRowVersion || root.ActiveDraftRevisionId != draftRevisionId)
        {
            return ConflictFailure<HomePageContent>(root.Id, root.ActiveDraftRevisionId, root.RowVersion);
        }

        return CmsResult<HomePageContent>.Success(root);
    }

    private async Task<CmsResult<ContactPageContent>> LoadContactRootAsync(
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var root = await dbContext.Set<ContactPageContent>()
            .SingleOrDefaultAsync(entity => !entity.IsArchived, cancellationToken);
        if (root is null)
        {
            return NotFoundFailure<ContactPageContent>("Contact page content was not found.");
        }

        if (root.RowVersion != expectedRowVersion || root.ActiveDraftRevisionId != draftRevisionId)
        {
            return ConflictFailure<ContactPageContent>(root.Id, root.ActiveDraftRevisionId, root.RowVersion);
        }

        return CmsResult<ContactPageContent>.Success(root);
    }

    private Task<DepartmentPageContent?> FindDepartmentAsync(string publicRouteKey, CancellationToken cancellationToken) =>
        dbContext.Set<DepartmentPageContent>()
            .SingleOrDefaultAsync(
                entity => !entity.IsArchived
                    && entity.PublicRouteKey == publicRouteKey,
                cancellationToken);

    private Task<List<CompanyValueRevision>> LoadCompanyValuesAsync(
        Guid revisionId,
        CancellationToken cancellationToken) =>
        dbContext.Set<CompanyValueRevision>()
            .AsNoTracking()
            .Where(value => value.CompanyProfileRevisionId == revisionId)
            .OrderBy(value => value.DisplayOrder)
            .ToListAsync(cancellationToken);

    private Task<List<HomeContentBlockRevision>> LoadHomeBlocksAsync(
        Guid revisionId,
        CancellationToken cancellationToken) =>
        dbContext.Set<HomeContentBlockRevision>()
            .AsNoTracking()
            .Where(block => block.HomePageContentRevisionId == revisionId)
            .OrderBy(block => block.DisplayOrder)
            .ToListAsync(cancellationToken);

    private Task<List<ContactPageSectionRevision>> LoadContactSectionsAsync(
        Guid revisionId,
        CancellationToken cancellationToken) =>
        dbContext.Set<ContactPageSectionRevision>()
            .AsNoTracking()
            .Where(section => section.ContactPageContentRevisionId == revisionId)
            .OrderBy(section => section.DisplayOrder)
            .ToListAsync(cancellationToken);

    private Task<List<DepartmentFeatureRevision>> LoadDepartmentFeaturesAsync(
        Guid revisionId,
        CancellationToken cancellationToken) =>
        dbContext.Set<DepartmentFeatureRevision>()
            .AsNoTracking()
            .Where(feature => feature.DepartmentRevisionId == revisionId)
            .OrderBy(feature => feature.DisplayOrder)
            .ToListAsync(cancellationToken);

    private void CloneCompanyValues(Guid draftRevisionId, IEnumerable<CompanyValueRevision> source)
    {
        foreach (var value in source)
        {
            dbContext.Set<CompanyValueRevision>().Add(new CompanyValueRevision
            {
                Id = Guid.NewGuid(),
                CompanyProfileRevisionId = draftRevisionId,
                Title = value.Title,
                Description = value.Description,
                DisplayOrder = value.DisplayOrder,
            });
        }
    }

    private void CloneHomeBlocks(Guid draftRevisionId, IEnumerable<HomeContentBlockRevision> source)
    {
        foreach (var block in source)
        {
            dbContext.Set<HomeContentBlockRevision>().Add(new HomeContentBlockRevision
            {
                Id = Guid.NewGuid(),
                HomePageContentRevisionId = draftRevisionId,
                BlockKind = block.BlockKind,
                Title = block.Title,
                Description = block.Description,
                DisplayOrder = block.DisplayOrder,
            });
        }
    }

    private void CloneDepartmentFeatures(Guid draftRevisionId, IEnumerable<DepartmentFeatureRevision> source)
    {
        foreach (var feature in source)
        {
            dbContext.Set<DepartmentFeatureRevision>().Add(new DepartmentFeatureRevision
            {
                Id = Guid.NewGuid(),
                DepartmentRevisionId = draftRevisionId,
                Title = feature.Title,
                Description = feature.Description,
                DisplayOrder = feature.DisplayOrder,
            });
        }
    }

    private async Task WriteAuditAsync(
        string action,
        string subjectKind,
        Guid subjectId,
        Guid? revisionId,
        string result,
        CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetActorAsync(cancellationToken);
        dbContext.Set<ContentAuthorizationAuditEvent>().Add(new ContentAuthorizationAuditEvent
        {
            Id = Guid.NewGuid(),
            OccurredAt = timeProvider.GetUtcNow(),
            ActorTenantId = actor.ActorTenantId,
            ActorObjectId = actor.ActorObjectId,
            Action = action,
            SubjectKind = subjectKind,
            SubjectId = subjectId,
            RevisionId = revisionId,
            Result = result,
            CorrelationId = actor.CorrelationId,
        });
        await Task.CompletedTask;
    }

    private async Task<CmsCompanyDraftDto> MapCompanyAsync(
        CompanyProfile root,
        CompanyProfileRevision revision,
        CancellationToken cancellationToken)
    {
        var values = await dbContext.Set<CompanyValueRevision>()
            .AsNoTracking()
            .Where(value => value.CompanyProfileRevisionId == revision.Id)
            .OrderBy(value => value.DisplayOrder)
            .Select(value => new CmsCompanyValueDraftDto(value.Id, value.Title, value.Description, value.DisplayOrder))
            .ToListAsync(cancellationToken);
        return new CmsCompanyDraftDto(
            root.Id,
            revision.Id,
            root.RowVersion,
            revision.Name,
            revision.Tagline,
            revision.Definition,
            revision.Story,
            revision.Vision,
            values);
    }

    private async Task<CmsHomeDraftDto> MapHomeAsync(
        HomePageContent root,
        HomePageContentRevision revision,
        CancellationToken cancellationToken)
    {
        var blocks = await dbContext.Set<HomeContentBlockRevision>()
            .AsNoTracking()
            .Where(block => block.HomePageContentRevisionId == revision.Id)
            .OrderBy(block => block.DisplayOrder)
            .Select(block => new CmsHomeBlockDraftDto(
                block.Id,
                block.BlockKind,
                block.Title,
                block.Description,
                block.DisplayOrder))
            .ToListAsync(cancellationToken);
        return new CmsHomeDraftDto(
            root.Id,
            revision.Id,
            root.RowVersion,
            revision.HeroHeadline,
            revision.HeroBody,
            blocks);
    }

    private async Task<CmsContactDraftDto> MapContactAsync(
        ContactPageContent root,
        ContactPageContentRevision revision,
        CancellationToken cancellationToken)
    {
        var sections = await dbContext.Set<ContactPageSectionRevision>()
            .AsNoTracking()
            .Where(section => section.ContactPageContentRevisionId == revision.Id)
            .OrderBy(section => section.DisplayOrder)
            .Select(section => new CmsContactSectionDraftDto(
                section.Id,
                section.SectionKind,
                section.Badge,
                section.Title,
                section.Subtitle,
                section.CtaLabel,
                section.BookingTitle,
                section.BookingDescription,
                section.DisplayOrder))
            .ToListAsync(cancellationToken);
        return new CmsContactDraftDto(root.Id, revision.Id, root.RowVersion, sections);
    }

    private static CmsContactChannelDraftDto MapChannel(ContactChannel channel, ContactChannelRevision revision) =>
        new(
            channel.Id,
            revision.Id,
            channel.RowVersion,
            revision.ChannelType,
            revision.Label,
            revision.Value,
            revision.Url,
            channel.CanonicalChannelKey,
            channel.DisplayOrder);

    private async Task<CmsDepartmentDraftDto> MapDepartmentAsync(
        DepartmentPageContent department,
        DepartmentRevision revision,
        CancellationToken cancellationToken)
    {
        var features = await dbContext.Set<DepartmentFeatureRevision>()
            .AsNoTracking()
            .Where(feature => feature.DepartmentRevisionId == revision.Id)
            .OrderBy(feature => feature.DisplayOrder)
            .Select(feature => new CmsDepartmentFeatureDraftDto(
                feature.Id,
                feature.Title,
                feature.Description,
                feature.DisplayOrder))
            .ToListAsync(cancellationToken);
        return new CmsDepartmentDraftDto(
            department.Id,
            revision.Id,
            department.RowVersion,
            department.PublicRouteKey ?? string.Empty,
            revision.Name,
            revision.Summary,
            revision.Description,
            revision.Tagline,
            revision.ShortDescription,
            revision.ListingTitle,
            revision.ListingBody,
            revision.LeadershipParagraph,
            features);
    }

    private static string ComputeCompanyChecksum(CompanyProfileRevision revision) =>
        Sha256Hex(
            revision.Name,
            revision.Tagline,
            revision.Definition,
            revision.Story,
            revision.Vision ?? string.Empty);

    private static string NormalizeField(string field) =>
        field.Replace("_", string.Empty, StringComparison.Ordinal).ToLowerInvariant();

    private static string Sha256Hex(params string[] parts)
    {
        var payload = string.Join('\n', parts);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    private static CmsResult<T> ValidationFailure<T>(string detail) =>
        CmsResult<T>.Failure(CmsErrorCodes.Validation, detail);

    private static CmsResult<T> NotFoundFailure<T>(string detail) =>
        CmsResult<T>.Failure(CmsErrorCodes.NotFound, detail);

    private static CmsResult<T> ConflictFailure<T>(Guid rootId, Guid? draftRevisionId, Guid rowVersion) =>
        CmsResult<T>.Failure(
            CmsErrorCodes.Conflict,
            "The draft is stale. Reload the active draft and retry.",
            new CmsConcurrencyConflictDto(rootId, draftRevisionId, rowVersion));
}
