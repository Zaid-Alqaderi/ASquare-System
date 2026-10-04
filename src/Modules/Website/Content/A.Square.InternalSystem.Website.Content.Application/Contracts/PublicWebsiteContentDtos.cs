namespace A.Square.InternalSystem.Website.Content.Application.Contracts;

public sealed record SiteValueDto(string Title, string Description, int DisplayOrder);

public sealed record SiteContactChannelDto(
    string ChannelType,
    string Label,
    string Value,
    string? Url,
    int DisplayOrder);

public sealed record SiteProfileDto(
    string Name,
    string Tagline,
    string Definition,
    string Story,
    string? Vision,
    IReadOnlyList<SiteValueDto> Values,
    IReadOnlyList<SiteContactChannelDto> ContactChannels);

public sealed record HomeContentBlockDto(
    string Kind,
    string Title,
    string Description,
    int DisplayOrder);

public sealed record HomePageContentDto(
    string? HeroHeadline,
    string? HeroBody,
    IReadOnlyList<HomeContentBlockDto> HomeBlocks);

public sealed record LegalDocumentSectionDto(
    string Title,
    IReadOnlyList<string> Paragraphs,
    int DisplayOrder);

public sealed record LegalDocumentDto(
    string Eyebrow,
    string Title,
    string Introduction,
    string LastUpdatedLabel,
    IReadOnlyList<LegalDocumentSectionDto> Sections);

public sealed record DepartmentListItemDto(
    string PublicRouteKey,
    string Slug,
    string Name,
    string Summary,
    int DisplayOrder);

public sealed record DepartmentFeatureDto(
    string Title,
    string? Description,
    int DisplayOrder);

public sealed record DepartmentServiceDto(
    string Slug,
    string Title,
    string Description,
    int DisplayOrder);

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

public sealed record ContactHeroDto(string Badge, string Title, string Subtitle);

public sealed record ContactIntentPathDto(
    string Badge,
    string Title,
    string Subtitle,
    string CtaLabel);

public sealed record ContactGeneralMeetingDto(
    string Badge,
    string Title,
    string Subtitle,
    string BookingTitle,
    string BookingDescription);

public sealed record ContactPageDto(
    ContactHeroDto Hero,
    ContactIntentPathDto ServicePath,
    ContactIntentPathDto CareerPath,
    ContactGeneralMeetingDto GeneralMeeting,
    IReadOnlyList<SiteContactChannelDto> ContactChannels);
