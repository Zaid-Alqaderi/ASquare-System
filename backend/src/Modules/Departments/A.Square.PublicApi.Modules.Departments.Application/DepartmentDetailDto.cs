namespace A.Square.PublicApi.Modules.Departments.Application;

public sealed record DepartmentDetailDto(
    string PublicRouteKey,
    string Slug,
    string Name,
    string Summary,
    string Description,
    string Tagline,
    string? ShortDescription,
    string? ListingTitle,
    string? ListingBody,
    string? LeadershipParagraph,
    int DisplayOrder,
    IReadOnlyList<DepartmentFeatureDto> Features,
    IReadOnlyList<DepartmentServiceDto> Services);
