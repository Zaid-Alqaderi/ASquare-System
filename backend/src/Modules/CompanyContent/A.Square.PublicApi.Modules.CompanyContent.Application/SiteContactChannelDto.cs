namespace A.Square.PublicApi.Modules.CompanyContent.Application;

public sealed record SiteContactChannelDto(
    string ChannelType,
    string Label,
    string Value,
    string? Url,
    int DisplayOrder);
