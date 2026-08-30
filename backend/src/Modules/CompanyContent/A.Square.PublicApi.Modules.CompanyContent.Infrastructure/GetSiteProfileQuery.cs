using A.Square.PublicApi.Modules.CompanyContent.Application;
using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.Modules.CompanyContent.Infrastructure;

internal sealed class GetSiteProfileQuery : IGetSiteProfileQuery
{
    private readonly PublicWebsiteDbContext _dbContext;

    public GetSiteProfileQuery(PublicWebsiteDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<SiteProfileDto?> ExecuteAsync(
        CancellationToken cancellationToken)
    {
        var profile = await (
                from root in _dbContext.Set<CompanyProfile>().AsNoTracking()
                join revision in _dbContext.Set<CompanyProfileRevision>().AsNoTracking()
                    on new
                    {
                        CompanyProfileId = root.Id,
                        Id = root.PublishedRevisionId!.Value,
                    }
                    equals new
                    {
                        revision.CompanyProfileId,
                        revision.Id,
                    }
                where root.IsPublished
                    && !root.IsArchived
                    && root.PublishedRevisionId != null
                select new
                {
                    root.Id,
                    RevisionId = revision.Id,
                    revision.Name,
                    revision.Tagline,
                    revision.Definition,
                    revision.Story,
                    revision.Vision,
                    revision.HomeHeroHeadline,
                    revision.HomeHeroBody,
                })
            .SingleOrDefaultAsync(cancellationToken);

        if (profile is null)
        {
            return null;
        }

        var values = await _dbContext.Set<CompanyValueRevision>()
            .AsNoTracking()
            .Where(value => value.CompanyProfileRevisionId == profile.RevisionId)
            .OrderBy(value => value.DisplayOrder)
            .ThenBy(value => value.Title)
            .ThenBy(value => value.Id)
            .Select(value => new SiteValueDto(
                value.Title,
                value.Description,
                value.DisplayOrder))
            .ToListAsync(cancellationToken);

        var homeBlocks = await _dbContext.Set<HomeContentBlockRevision>()
            .AsNoTracking()
            .Where(block =>
                block.CompanyProfileRevisionId == profile.RevisionId
                && (block.BlockKind == HomeBlockKinds.Mission
                    || block.BlockKind == HomeBlockKinds.Ecosystem
                    || block.BlockKind == HomeBlockKinds.GivingBack
                    || block.BlockKind == HomeBlockKinds.CallToAction))
            .OrderBy(block => block.DisplayOrder)
            .ThenBy(block => block.BlockKind)
            .ThenBy(block => block.Id)
            .Select(block => new SiteHomeBlockDto(
                block.BlockKind,
                block.Title,
                block.Description,
                block.DisplayOrder))
            .ToListAsync(cancellationToken);

        var contactChannels = await (
                from catalog in _dbContext.Set<ContactCatalog>().AsNoTracking()
                join catalogRevision in _dbContext.Set<ContactCatalogRevision>().AsNoTracking()
                    on new
                    {
                        ContactCatalogId = catalog.Id,
                        Id = catalog.PublishedRevisionId!.Value,
                    }
                    equals new
                    {
                        catalogRevision.ContactCatalogId,
                        catalogRevision.Id,
                    }
                join entry in _dbContext.Set<ContactCatalogEntry>().AsNoTracking()
                    on catalogRevision.Id equals entry.ContactCatalogRevisionId
                join channel in _dbContext.Set<ContactChannel>().AsNoTracking()
                    on entry.ContactChannelId equals channel.Id
                join channelRevision in _dbContext.Set<ContactChannelRevision>().AsNoTracking()
                    on new
                    {
                        ContactChannelId = channel.Id,
                        Id = channel.PublishedRevisionId!.Value,
                    }
                    equals new
                    {
                        channelRevision.ContactChannelId,
                        channelRevision.Id,
                    }
                where catalog.CompanyProfileId == profile.Id
                    && !catalog.IsArchived
                    && catalog.PublishedRevisionId != null
                    && channel.IsPublished
                    && !channel.IsArchived
                    && channel.PublishedRevisionId != null
                    && (channelRevision.ChannelType == ContactChannelTypes.Email
                        || channelRevision.ChannelType == ContactChannelTypes.Social)
                    && (channel.CanonicalChannelKey == null
                        || channel.CanonicalChannelKey == ContactChannelCanonicalKeys.Email
                        || channel.CanonicalChannelKey == ContactChannelCanonicalKeys.Instagram)
                orderby entry.DisplayOrder, channelRevision.ChannelType, channelRevision.Label, channel.Id
                select new SiteContactChannelDto(
                    channelRevision.ChannelType,
                    channelRevision.Label,
                    channelRevision.Value,
                    channelRevision.Url,
                    entry.DisplayOrder))
            .ToListAsync(cancellationToken);

        return new SiteProfileDto(
            profile.Name,
            profile.Tagline,
            profile.Definition,
            profile.Story,
            profile.Vision,
            profile.HomeHeroHeadline,
            profile.HomeHeroBody,
            values,
            homeBlocks,
            contactChannels);
    }
}
