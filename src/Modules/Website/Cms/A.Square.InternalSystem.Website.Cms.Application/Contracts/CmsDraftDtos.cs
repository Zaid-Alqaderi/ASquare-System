namespace A.Square.InternalSystem.Website.Cms.Application.Contracts;

public sealed record CmsDraftEnvelope(Guid RootId, Guid DraftRevisionId, Guid RowVersion);

public sealed record CmsCompanyValueDraftDto(Guid Id, string Title, string Description, int DisplayOrder);

public sealed record CmsCompanyDraftDto(
    Guid RootId,
    Guid DraftRevisionId,
    Guid RowVersion,
    string Name,
    string Tagline,
    string Definition,
    string Story,
    string? Vision,
    IReadOnlyList<CmsCompanyValueDraftDto> Values);

public sealed record CmsHomeBlockDraftDto(
    Guid Id,
    string BlockKind,
    string Title,
    string Description,
    int DisplayOrder);

public sealed record CmsHomeDraftDto(
    Guid RootId,
    Guid DraftRevisionId,
    Guid RowVersion,
    string? HeroHeadline,
    string? HeroBody,
    IReadOnlyList<CmsHomeBlockDraftDto> Blocks);

public sealed record CmsContactSectionDraftDto(
    Guid Id,
    string SectionKind,
    string Badge,
    string Title,
    string Subtitle,
    string? CtaLabel,
    string? BookingTitle,
    string? BookingDescription,
    int DisplayOrder);

public sealed record CmsContactDraftDto(
    Guid RootId,
    Guid DraftRevisionId,
    Guid RowVersion,
    IReadOnlyList<CmsContactSectionDraftDto> Sections);

public sealed record CmsContactChannelDraftDto(
    Guid RootId,
    Guid DraftRevisionId,
    Guid RowVersion,
    string ChannelType,
    string Label,
    string Value,
    string? Url,
    string? CanonicalChannelKey,
    int DisplayOrder);

public sealed record CmsContactChannelListItemDto(
    Guid Id,
    string ChannelType,
    string Label,
    string Value,
    string? Url,
    string? CanonicalChannelKey,
    int DisplayOrder,
    bool IsPublished,
    bool HasActiveDraft,
    Guid RowVersion);

public sealed record CmsDepartmentFeatureDraftDto(
    Guid Id,
    string Title,
    string? Description,
    int DisplayOrder);

public sealed record CmsDepartmentDraftDto(
    Guid RootId,
    Guid DraftRevisionId,
    Guid RowVersion,
    string PublicRouteKey,
    string Name,
    string Summary,
    string Description,
    string Tagline,
    string? ShortDescription,
    string? ListingTitle,
    string? ListingBody,
    string? LeadershipParagraph,
    IReadOnlyList<CmsDepartmentFeatureDraftDto> Features);

public sealed record CmsConcurrencyConflictDto(Guid RootId, Guid? DraftRevisionId, Guid RowVersion);
