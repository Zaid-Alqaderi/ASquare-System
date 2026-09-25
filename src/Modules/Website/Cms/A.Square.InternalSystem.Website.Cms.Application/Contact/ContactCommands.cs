using A.Square.InternalSystem.Website.Cms.Application.Contracts;
using A.Square.InternalSystem.Website.Cms.Application.Ports;

namespace A.Square.InternalSystem.Website.Cms.Application.Contact;

public sealed record UpdateContactSectionFieldCommand(
    string SectionKind,
    string Field,
    string? Value,
    Guid DraftRevisionId,
    Guid ExpectedRowVersion);

public sealed record PublishContactCommand(Guid DraftRevisionId, Guid ExpectedRowVersion);

public sealed record UpdateContactChannelFieldCommand(
    Guid ChannelId,
    string Field,
    string? Value,
    Guid DraftRevisionId,
    Guid ExpectedRowVersion);

public sealed record PublishContactChannelCommand(
    Guid ChannelId,
    Guid DraftRevisionId,
    Guid ExpectedRowVersion);

public interface IGetOrCreateContactDraft
{
    Task<CmsResult<CmsContactDraftDto>> ExecuteAsync(CancellationToken cancellationToken);
}

public interface IUpdateContactSectionField
{
    Task<CmsResult<CmsContactDraftDto>> ExecuteAsync(
        UpdateContactSectionFieldCommand command,
        CancellationToken cancellationToken);
}

public interface IPublishContact
{
    Task<CmsResult<CmsDraftEnvelope>> ExecuteAsync(PublishContactCommand command, CancellationToken cancellationToken);
}

public interface IListContactChannels
{
    Task<CmsResult<IReadOnlyList<CmsContactChannelListItemDto>>> ExecuteAsync(CancellationToken cancellationToken);
}

public interface IGetOrCreateContactChannelDraft
{
    Task<CmsResult<CmsContactChannelDraftDto>> ExecuteAsync(Guid channelId, CancellationToken cancellationToken);
}

public interface IUpdateContactChannelField
{
    Task<CmsResult<CmsContactChannelDraftDto>> ExecuteAsync(
        UpdateContactChannelFieldCommand command,
        CancellationToken cancellationToken);
}

public interface IPublishContactChannel
{
    Task<CmsResult<CmsDraftEnvelope>> ExecuteAsync(
        PublishContactChannelCommand command,
        CancellationToken cancellationToken);
}

public sealed class GetOrCreateContactDraftHandler(IWebsiteCmsStore store) : IGetOrCreateContactDraft
{
    public Task<CmsResult<CmsContactDraftDto>> ExecuteAsync(CancellationToken cancellationToken) =>
        store.GetOrCreateContactDraftAsync(cancellationToken);
}

public sealed class UpdateContactSectionFieldHandler(IWebsiteCmsStore store) : IUpdateContactSectionField
{
    public Task<CmsResult<CmsContactDraftDto>> ExecuteAsync(
        UpdateContactSectionFieldCommand command,
        CancellationToken cancellationToken) =>
        store.UpdateContactSectionFieldAsync(
            command.SectionKind,
            command.Field,
            command.Value,
            command.DraftRevisionId,
            command.ExpectedRowVersion,
            cancellationToken);
}

public sealed class PublishContactHandler(IWebsiteCmsStore store) : IPublishContact
{
    public Task<CmsResult<CmsDraftEnvelope>> ExecuteAsync(
        PublishContactCommand command,
        CancellationToken cancellationToken) =>
        store.PublishContactAsync(
            command.DraftRevisionId,
            command.ExpectedRowVersion,
            cancellationToken);
}

public sealed class ListContactChannelsHandler(IWebsiteCmsStore store) : IListContactChannels
{
    public Task<CmsResult<IReadOnlyList<CmsContactChannelListItemDto>>> ExecuteAsync(
        CancellationToken cancellationToken) =>
        store.ListContactChannelsAsync(cancellationToken);
}

public sealed class GetOrCreateContactChannelDraftHandler(IWebsiteCmsStore store) : IGetOrCreateContactChannelDraft
{
    public Task<CmsResult<CmsContactChannelDraftDto>> ExecuteAsync(
        Guid channelId,
        CancellationToken cancellationToken) =>
        store.GetOrCreateContactChannelDraftAsync(channelId, cancellationToken);
}

public sealed class UpdateContactChannelFieldHandler(IWebsiteCmsStore store) : IUpdateContactChannelField
{
    public Task<CmsResult<CmsContactChannelDraftDto>> ExecuteAsync(
        UpdateContactChannelFieldCommand command,
        CancellationToken cancellationToken) =>
        store.UpdateContactChannelFieldAsync(
            command.ChannelId,
            command.Field,
            command.Value,
            command.DraftRevisionId,
            command.ExpectedRowVersion,
            cancellationToken);
}

public sealed class PublishContactChannelHandler(IWebsiteCmsStore store) : IPublishContactChannel
{
    public Task<CmsResult<CmsDraftEnvelope>> ExecuteAsync(
        PublishContactChannelCommand command,
        CancellationToken cancellationToken) =>
        store.PublishContactChannelAsync(
            command.ChannelId,
            command.DraftRevisionId,
            command.ExpectedRowVersion,
            cancellationToken);
}
