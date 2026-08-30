namespace A.Square.PublicApi.Modules.CompanyContent.Application;

public sealed record SiteProfileDto(
    string Name,
    string Tagline,
    string Definition,
    string Story,
    string? Vision,
    string? HomeHeroHeadline,
    string? HomeHeroBody,
    IReadOnlyList<SiteValueDto> Values,
    IReadOnlyList<SiteHomeBlockDto> HomeBlocks,
    IReadOnlyList<SiteContactChannelDto> ContactChannels);
