using A.Square.InternalSystem.Website.Content.Application.Contracts;

namespace A.Square.InternalSystem.Website.Content.Application.Ports;

public interface IPublishedWebsiteContentQueries
{
    Task<SiteProfileDto?> GetSiteProfileAsync(CancellationToken cancellationToken);

    Task<HomePageContentDto?> GetHomeContentAsync(CancellationToken cancellationToken);

    Task<LegalDocumentDto?> GetLegalDocumentByKindSlugAsync(string kindSlug, CancellationToken cancellationToken);

    Task<IReadOnlyList<DepartmentListItemDto>> ListDepartmentsAsync(CancellationToken cancellationToken);

    Task<DepartmentDetailDto?> GetDepartmentBySlugAsync(string slug, CancellationToken cancellationToken);

    Task<ContactPageDto?> GetContactPageAsync(CancellationToken cancellationToken);
}
