using A.Square.InternalApi.Modules.ContentGovernance.Application;

namespace A.Square.InternalApi.Modules.ContentGovernance.Api;

public sealed record SaveSiteDraftRequest(long ExpectedVersion, SiteDraftContentRequest Content);

public sealed record SiteDraftContentRequest(
    string Name,
    string Tagline,
    string Definition,
    string Story,
    string? Vision,
    string? HomeHeroHeadline,
    string? HomeHeroBody,
    IReadOnlyList<HomeBlockContentDto> HomeBlocks,
    IReadOnlyList<CompanyValueContentDto> Values);

public sealed record SaveDepartmentDraftRequest(
    long ExpectedVersion,
    DepartmentDraftContentRequest Content);

public sealed record DepartmentDraftContentRequest(
    string Name,
    string Summary,
    string Description,
    string Tagline,
    string? ShortDescription,
    string? ListingTitle,
    string? ListingBody,
    string? LeadershipParagraph,
    IReadOnlyList<DepartmentFeatureContentDto> Features);

public sealed record SaveCatalogDraftRequest(long ExpectedVersion, IReadOnlyList<Guid> SubjectIds);
