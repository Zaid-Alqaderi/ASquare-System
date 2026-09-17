using A.Square.InternalSystem.Website.Content.Application.Contracts;
using A.Square.InternalSystem.Website.Content.Application.Ports;

namespace A.Square.InternalSystem.Website.Content.Application.Legal.GetLegalDocument;

public interface IGetLegalDocument
{
    Task<LegalDocumentDto?> ExecuteAsync(string kindSlug, CancellationToken cancellationToken);
}

public sealed class GetLegalDocumentHandler(IPublishedWebsiteContentQueries queries) : IGetLegalDocument
{
    public Task<LegalDocumentDto?> ExecuteAsync(string kindSlug, CancellationToken cancellationToken) =>
        queries.GetLegalDocumentByKindSlugAsync(kindSlug, cancellationToken);
}
