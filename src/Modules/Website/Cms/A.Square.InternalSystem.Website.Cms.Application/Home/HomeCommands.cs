using A.Square.InternalSystem.Website.Cms.Application.Contracts;
using A.Square.InternalSystem.Website.Cms.Application.Ports;

namespace A.Square.InternalSystem.Website.Cms.Application.Home;

public sealed record UpdateHomeFieldCommand(
    string Field,
    string? Value,
    Guid DraftRevisionId,
    long ExpectedRowVersion);

public sealed record UpdateHomeBlockFieldCommand(
    string BlockKind,
    string Field,
    string Value,
    Guid DraftRevisionId,
    long ExpectedRowVersion);

public sealed record PublishHomeCommand(Guid DraftRevisionId, long ExpectedRowVersion);

public interface IGetOrCreateHomeDraft
{
    Task<CmsResult<CmsHomeDraftDto>> ExecuteAsync(CancellationToken cancellationToken);
}

public interface IUpdateHomeField
{
    Task<CmsResult<CmsHomeDraftDto>> ExecuteAsync(UpdateHomeFieldCommand command, CancellationToken cancellationToken);
}

public interface IUpdateHomeBlockField
{
    Task<CmsResult<CmsHomeDraftDto>> ExecuteAsync(
        UpdateHomeBlockFieldCommand command,
        CancellationToken cancellationToken);
}

public interface IPublishHome
{
    Task<CmsResult<CmsDraftEnvelope>> ExecuteAsync(PublishHomeCommand command, CancellationToken cancellationToken);
}

public sealed class GetOrCreateHomeDraftHandler(IWebsiteCmsStore store) : IGetOrCreateHomeDraft
{
    public Task<CmsResult<CmsHomeDraftDto>> ExecuteAsync(CancellationToken cancellationToken) =>
        store.GetOrCreateHomeDraftAsync(cancellationToken);
}

public sealed class UpdateHomeFieldHandler(IWebsiteCmsStore store) : IUpdateHomeField
{
    public Task<CmsResult<CmsHomeDraftDto>> ExecuteAsync(
        UpdateHomeFieldCommand command,
        CancellationToken cancellationToken) =>
        store.UpdateHomeFieldAsync(
            command.Field,
            command.Value,
            command.DraftRevisionId,
            command.ExpectedRowVersion,
            cancellationToken);
}

public sealed class UpdateHomeBlockFieldHandler(IWebsiteCmsStore store) : IUpdateHomeBlockField
{
    public Task<CmsResult<CmsHomeDraftDto>> ExecuteAsync(
        UpdateHomeBlockFieldCommand command,
        CancellationToken cancellationToken) =>
        store.UpdateHomeBlockFieldAsync(
            command.BlockKind,
            command.Field,
            command.Value,
            command.DraftRevisionId,
            command.ExpectedRowVersion,
            cancellationToken);
}

public sealed class PublishHomeHandler(IWebsiteCmsStore store) : IPublishHome
{
    public Task<CmsResult<CmsDraftEnvelope>> ExecuteAsync(
        PublishHomeCommand command,
        CancellationToken cancellationToken) =>
        store.PublishHomeAsync(
            command.DraftRevisionId,
            command.ExpectedRowVersion,
            cancellationToken);
}
