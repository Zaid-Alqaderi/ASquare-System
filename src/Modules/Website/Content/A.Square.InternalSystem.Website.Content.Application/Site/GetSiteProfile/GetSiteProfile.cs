using A.Square.InternalSystem.Website.Content.Application.Contracts;
using A.Square.InternalSystem.Website.Content.Application.Ports;

namespace A.Square.InternalSystem.Website.Content.Application.Site.GetSiteProfile;

public interface IGetSiteProfile
{
    Task<SiteProfileDto?> ExecuteAsync(CancellationToken cancellationToken);
}

public sealed class GetSiteProfileHandler(IPublishedWebsiteContentQueries queries) : IGetSiteProfile
{
    public Task<SiteProfileDto?> ExecuteAsync(CancellationToken cancellationToken) =>
        queries.GetSiteProfileAsync(cancellationToken);
}
