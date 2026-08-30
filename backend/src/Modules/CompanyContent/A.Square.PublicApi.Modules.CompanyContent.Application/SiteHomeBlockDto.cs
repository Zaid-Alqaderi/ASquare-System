namespace A.Square.PublicApi.Modules.CompanyContent.Application;

public sealed record SiteHomeBlockDto(
    string Kind,
    string Title,
    string Description,
    int DisplayOrder);
