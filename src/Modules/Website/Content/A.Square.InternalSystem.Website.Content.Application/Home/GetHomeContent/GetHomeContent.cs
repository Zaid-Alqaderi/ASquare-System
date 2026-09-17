using A.Square.InternalSystem.Website.Content.Application.Contracts;
using A.Square.InternalSystem.Website.Content.Application.Ports;

namespace A.Square.InternalSystem.Website.Content.Application.Home.GetHomeContent;

public interface IGetHomeContent
{
    Task<HomePageContentDto?> ExecuteAsync(CancellationToken cancellationToken);
}

public sealed class GetHomeContentHandler(IPublishedWebsiteContentQueries queries) : IGetHomeContent
{
    public Task<HomePageContentDto?> ExecuteAsync(CancellationToken cancellationToken) =>
        queries.GetHomeContentAsync(cancellationToken);
}
