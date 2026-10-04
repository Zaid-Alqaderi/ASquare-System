using A.Square.InternalSystem.Website.Content.Application.Contracts;
using A.Square.InternalSystem.Website.Content.Application.Ports;

namespace A.Square.InternalSystem.Website.Content.Application.Contact.GetContactPage;

public interface IGetContactPage
{
    Task<ContactPageDto?> ExecuteAsync(CancellationToken cancellationToken);
}

public sealed class GetContactPageHandler(IPublishedWebsiteContentQueries queries) : IGetContactPage
{
    public Task<ContactPageDto?> ExecuteAsync(CancellationToken cancellationToken) =>
        queries.GetContactPageAsync(cancellationToken);
}
