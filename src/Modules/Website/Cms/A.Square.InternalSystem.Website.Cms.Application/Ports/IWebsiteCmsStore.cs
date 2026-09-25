using A.Square.InternalSystem.Website.Cms.Application.Contracts;

namespace A.Square.InternalSystem.Website.Cms.Application.Ports;

public interface IWebsiteCmsStore
{
    Task<CmsResult<CmsCompanyDraftDto>> GetOrCreateCompanyDraftAsync(CancellationToken cancellationToken);

    Task<CmsResult<CmsCompanyDraftDto>> UpdateCompanyFieldAsync(
        string field,
        string? value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken);

    Task<CmsResult<CmsCompanyDraftDto>> UpdateCompanyValueFieldAsync(
        Guid valueId,
        string field,
        string value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken);

    Task<CmsResult<CmsDraftEnvelope>> PublishCompanyAsync(
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken);

    Task<CmsResult<CmsHomeDraftDto>> GetOrCreateHomeDraftAsync(CancellationToken cancellationToken);

    Task<CmsResult<CmsHomeDraftDto>> UpdateHomeFieldAsync(
        string field,
        string? value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken);

    Task<CmsResult<CmsHomeDraftDto>> UpdateHomeBlockFieldAsync(
        string blockKind,
        string field,
        string value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken);

    Task<CmsResult<CmsDraftEnvelope>> PublishHomeAsync(
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken);

    Task<CmsResult<CmsContactDraftDto>> GetOrCreateContactDraftAsync(CancellationToken cancellationToken);

    Task<CmsResult<CmsContactDraftDto>> UpdateContactSectionFieldAsync(
        string sectionKind,
        string field,
        string? value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken);

    Task<CmsResult<CmsDraftEnvelope>> PublishContactAsync(
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken);

    Task<CmsResult<IReadOnlyList<CmsContactChannelListItemDto>>> ListContactChannelsAsync(
        CancellationToken cancellationToken);

    Task<CmsResult<CmsContactChannelDraftDto>> GetOrCreateContactChannelDraftAsync(
        Guid channelId,
        CancellationToken cancellationToken);

    Task<CmsResult<CmsContactChannelDraftDto>> UpdateContactChannelFieldAsync(
        Guid channelId,
        string field,
        string? value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken);

    Task<CmsResult<CmsDraftEnvelope>> PublishContactChannelAsync(
        Guid channelId,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken);

    Task<CmsResult<CmsDepartmentDraftDto>> GetOrCreateDepartmentDraftAsync(
        string publicRouteKey,
        CancellationToken cancellationToken);

    Task<CmsResult<CmsDepartmentDraftDto>> UpdateDepartmentFieldAsync(
        string publicRouteKey,
        string field,
        string? value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken);

    Task<CmsResult<CmsDepartmentDraftDto>> UpdateDepartmentFeatureFieldAsync(
        string publicRouteKey,
        Guid featureId,
        string field,
        string? value,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken);

    Task<CmsResult<CmsDraftEnvelope>> PublishDepartmentAsync(
        string publicRouteKey,
        Guid draftRevisionId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken);
}
