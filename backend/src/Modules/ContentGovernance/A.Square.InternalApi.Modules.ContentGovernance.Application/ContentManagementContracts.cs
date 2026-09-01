namespace A.Square.InternalApi.Modules.ContentGovernance.Application;

public enum ContentOperationError
{
    None = 0,
    NotFound = 1,
    Validation = 2,
    Conflict = 3,
    DependencyUnavailable = 4,
}

public sealed record ContentOperationResult<T>(T? Value, ContentOperationError Error, string? ErrorCode)
{
    public static ContentOperationResult<T> Success(T value) =>
        new(value, ContentOperationError.None, null);

    public static ContentOperationResult<T> Failure(ContentOperationError error, string errorCode) =>
        new(default, error, errorCode);
}

public sealed record ContentActorContext(
    Guid TenantId,
    Guid ObjectId,
    Guid CorrelationId,
    string? BusinessRole = null,
    IReadOnlyCollection<Guid>? DepartmentIds = null,
    bool IsAdministrationCommitteeMember = false);

public sealed record ContentRevisionMetadataDto(
    Guid RevisionId,
    DateTimeOffset CreatedAt,
    Guid? CreatedByTenantId,
    Guid? CreatedByObjectId,
    bool IsActiveDraft,
    bool IsPublished,
    Guid? PublicationEventId,
    DateTimeOffset? PublishedAt,
    Guid? PublishedByTenantId,
    Guid? PublishedByObjectId);

public sealed record ContentHistoryPageDto(
    IReadOnlyList<ContentRevisionMetadataDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record HomeBlockContentDto(
    string Kind,
    string Title,
    string Description,
    int DisplayOrder);

public sealed record CompanyValueContentDto(
    string Title,
    string Description,
    int DisplayOrder);

public sealed record SiteRevisionDto(
    Guid RevisionId,
    string Name,
    string Tagline,
    string Definition,
    string Story,
    string? Vision,
    string? HomeHeroHeadline,
    string? HomeHeroBody,
    IReadOnlyList<HomeBlockContentDto> HomeBlocks,
    IReadOnlyList<CompanyValueContentDto> Values,
    DateTimeOffset CreatedAt);

public sealed record SiteContentDto(
    Guid Id,
    long RowVersion,
    bool IsArchived,
    SiteRevisionDto? ActiveDraft,
    SiteRevisionDto? Published);

public sealed record SaveSiteDraftCommand(
    long ExpectedVersion,
    string Name,
    string Tagline,
    string Definition,
    string Story,
    string? Vision,
    string? HomeHeroHeadline,
    string? HomeHeroBody,
    IReadOnlyList<HomeBlockContentDto> HomeBlocks,
    IReadOnlyList<CompanyValueContentDto> Values);

public sealed record DepartmentFeatureContentDto(
    string Title,
    string? Description,
    int DisplayOrder);

public sealed record DepartmentRevisionDto(
    Guid RevisionId,
    string Name,
    string Summary,
    string Description,
    string Tagline,
    string? ShortDescription,
    string? ListingTitle,
    string? ListingBody,
    string? LeadershipParagraph,
    IReadOnlyList<DepartmentFeatureContentDto> Features,
    DateTimeOffset CreatedAt);

public sealed record DepartmentContentDto(
    Guid Id,
    string Slug,
    string PublicRouteKey,
    long RowVersion,
    bool IsArchived,
    DepartmentRevisionDto? ActiveDraft,
    DepartmentRevisionDto? Published);

public sealed record SaveDepartmentDraftCommand(
    long ExpectedVersion,
    string Name,
    string Summary,
    string Description,
    string Tagline,
    string? ShortDescription,
    string? ListingTitle,
    string? ListingBody,
    string? LeadershipParagraph,
    IReadOnlyList<DepartmentFeatureContentDto> Features);

public sealed record PublishContentCommand(Guid RevisionId, long ExpectedVersion);

public sealed record RestoreContentCommand(Guid RevisionId, long ExpectedVersion);

public sealed record UnpublishContentCommand(long ExpectedVersion);

public enum ContentCatalogKind
{
    Departments = 1,
    Contacts = 2,
}

public sealed record CatalogEntryDto(Guid SubjectId, int DisplayOrder);

public sealed record CatalogRevisionDto(
    Guid RevisionId,
    IReadOnlyList<CatalogEntryDto> Entries,
    DateTimeOffset CreatedAt);

public sealed record ContentCatalogDto(
    Guid Id,
    ContentCatalogKind Kind,
    long RowVersion,
    bool IsArchived,
    CatalogRevisionDto? ActiveDraft,
    CatalogRevisionDto? Published);

public sealed record SaveCatalogDraftCommand(long ExpectedVersion, IReadOnlyList<Guid> SubjectIds);

public sealed class UnavailableContentManagementService : IContentManagementService
{
    public Task<ContentOperationResult<SiteContentDto>> GetSiteAsync(ContentActorContext actor, CancellationToken cancellationToken) => Failure<SiteContentDto>();
    public Task<ContentOperationResult<ContentHistoryPageDto>> GetSiteHistoryAsync(int page, int pageSize, ContentActorContext actor, CancellationToken cancellationToken) => Failure<ContentHistoryPageDto>();
    public Task<ContentOperationResult<SiteContentDto>> SaveSiteDraftAsync(SaveSiteDraftCommand command, ContentActorContext actor, CancellationToken cancellationToken) => Failure<SiteContentDto>();
    public Task<ContentOperationResult<SiteContentDto>> RestoreSiteDraftAsync(RestoreContentCommand command, ContentActorContext actor, CancellationToken cancellationToken) => Failure<SiteContentDto>();
    public Task<ContentOperationResult<SiteContentDto>> PublishSiteAsync(PublishContentCommand command, ContentActorContext actor, CancellationToken cancellationToken) => Failure<SiteContentDto>();
    public Task<ContentOperationResult<SiteContentDto>> UnpublishSiteAsync(UnpublishContentCommand command, ContentActorContext actor, CancellationToken cancellationToken) => Failure<SiteContentDto>();
    public Task<ContentOperationResult<DepartmentContentDto>> GetDepartmentAsync(Guid departmentId, ContentActorContext actor, CancellationToken cancellationToken) => Failure<DepartmentContentDto>();
    public Task<ContentOperationResult<DepartmentContentDto>> SaveDepartmentDraftAsync(Guid departmentId, SaveDepartmentDraftCommand command, ContentActorContext actor, CancellationToken cancellationToken) => Failure<DepartmentContentDto>();
    public Task<ContentOperationResult<DepartmentContentDto>> RestoreDepartmentDraftAsync(Guid departmentId, RestoreContentCommand command, ContentActorContext actor, CancellationToken cancellationToken) => Failure<DepartmentContentDto>();
    public Task<ContentOperationResult<DepartmentContentDto>> PublishDepartmentAsync(Guid departmentId, PublishContentCommand command, ContentActorContext actor, CancellationToken cancellationToken) => Failure<DepartmentContentDto>();
    public Task<ContentOperationResult<DepartmentContentDto>> UnpublishDepartmentAsync(Guid departmentId, UnpublishContentCommand command, ContentActorContext actor, CancellationToken cancellationToken) => Failure<DepartmentContentDto>();
    public Task<ContentOperationResult<ContentCatalogDto>> GetCatalogAsync(ContentCatalogKind kind, ContentActorContext actor, CancellationToken cancellationToken) => Failure<ContentCatalogDto>();
    public Task<ContentOperationResult<ContentCatalogDto>> SaveCatalogDraftAsync(ContentCatalogKind kind, SaveCatalogDraftCommand command, ContentActorContext actor, CancellationToken cancellationToken) => Failure<ContentCatalogDto>();
    public Task<ContentOperationResult<ContentCatalogDto>> PublishCatalogAsync(ContentCatalogKind kind, PublishContentCommand command, ContentActorContext actor, CancellationToken cancellationToken) => Failure<ContentCatalogDto>();

    private static Task<ContentOperationResult<T>> Failure<T>() =>
        Task.FromResult(ContentOperationResult<T>.Failure(ContentOperationError.DependencyUnavailable, "ASQ-WEBSITE-CONTENT-MANAGEMENT-UNAVAILABLE"));
}

public interface IContentMutationReadiness
{
    ValueTask<bool> IsReadyAsync(CancellationToken cancellationToken = default);
}

public interface IContentManagementService
{
    Task<ContentOperationResult<SiteContentDto>> GetSiteAsync(
        ContentActorContext actor,
        CancellationToken cancellationToken);

    Task<ContentOperationResult<ContentHistoryPageDto>> GetSiteHistoryAsync(
        int page,
        int pageSize,
        ContentActorContext actor,
        CancellationToken cancellationToken);

    Task<ContentOperationResult<SiteContentDto>> SaveSiteDraftAsync(
        SaveSiteDraftCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken);

    Task<ContentOperationResult<SiteContentDto>> RestoreSiteDraftAsync(
        RestoreContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken);

    Task<ContentOperationResult<SiteContentDto>> PublishSiteAsync(
        PublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken);

    Task<ContentOperationResult<SiteContentDto>> UnpublishSiteAsync(
        UnpublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken);

    Task<ContentOperationResult<DepartmentContentDto>> GetDepartmentAsync(
        Guid departmentId,
        ContentActorContext actor,
        CancellationToken cancellationToken);

    Task<ContentOperationResult<DepartmentContentDto>> SaveDepartmentDraftAsync(
        Guid departmentId,
        SaveDepartmentDraftCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken);

    Task<ContentOperationResult<DepartmentContentDto>> RestoreDepartmentDraftAsync(
        Guid departmentId,
        RestoreContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken);

    Task<ContentOperationResult<DepartmentContentDto>> PublishDepartmentAsync(
        Guid departmentId,
        PublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken);

    Task<ContentOperationResult<DepartmentContentDto>> UnpublishDepartmentAsync(
        Guid departmentId,
        UnpublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken);

    Task<ContentOperationResult<ContentCatalogDto>> GetCatalogAsync(
        ContentCatalogKind kind,
        ContentActorContext actor,
        CancellationToken cancellationToken);

    Task<ContentOperationResult<ContentCatalogDto>> SaveCatalogDraftAsync(
        ContentCatalogKind kind,
        SaveCatalogDraftCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken);

    Task<ContentOperationResult<ContentCatalogDto>> PublishCatalogAsync(
        ContentCatalogKind kind,
        PublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken);
}
