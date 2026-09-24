using A.Square.InternalSystem.Website.Cms.Application.Contracts;
using A.Square.InternalSystem.Website.Cms.Application.Ports;

namespace A.Square.InternalSystem.Website.Cms.Application.Company;

public sealed record UpdateCompanyFieldCommand(
    string Field,
    string? Value,
    Guid DraftRevisionId,
    Guid ExpectedRowVersion);

public sealed record UpdateCompanyValueFieldCommand(
    Guid ValueId,
    string Field,
    string Value,
    Guid DraftRevisionId,
    Guid ExpectedRowVersion);

public sealed record PublishCompanyCommand(Guid DraftRevisionId, Guid ExpectedRowVersion);

public interface IGetOrCreateCompanyDraft
{
    Task<CmsResult<CmsCompanyDraftDto>> ExecuteAsync(CancellationToken cancellationToken);
}

public interface IUpdateCompanyField
{
    Task<CmsResult<CmsCompanyDraftDto>> ExecuteAsync(
        UpdateCompanyFieldCommand command,
        CancellationToken cancellationToken);
}

public interface IUpdateCompanyValueField
{
    Task<CmsResult<CmsCompanyDraftDto>> ExecuteAsync(
        UpdateCompanyValueFieldCommand command,
        CancellationToken cancellationToken);
}

public interface IPublishCompany
{
    Task<CmsResult<CmsDraftEnvelope>> ExecuteAsync(
        PublishCompanyCommand command,
        CancellationToken cancellationToken);
}

public sealed class GetOrCreateCompanyDraftHandler(IWebsiteCmsStore store) : IGetOrCreateCompanyDraft
{
    public Task<CmsResult<CmsCompanyDraftDto>> ExecuteAsync(CancellationToken cancellationToken) =>
        store.GetOrCreateCompanyDraftAsync(cancellationToken);
}

public sealed class UpdateCompanyFieldHandler(IWebsiteCmsStore store) : IUpdateCompanyField
{
    public Task<CmsResult<CmsCompanyDraftDto>> ExecuteAsync(
        UpdateCompanyFieldCommand command,
        CancellationToken cancellationToken) =>
        store.UpdateCompanyFieldAsync(
            command.Field,
            command.Value,
            command.DraftRevisionId,
            command.ExpectedRowVersion,
            cancellationToken);
}

public sealed class UpdateCompanyValueFieldHandler(IWebsiteCmsStore store) : IUpdateCompanyValueField
{
    public Task<CmsResult<CmsCompanyDraftDto>> ExecuteAsync(
        UpdateCompanyValueFieldCommand command,
        CancellationToken cancellationToken) =>
        store.UpdateCompanyValueFieldAsync(
            command.ValueId,
            command.Field,
            command.Value,
            command.DraftRevisionId,
            command.ExpectedRowVersion,
            cancellationToken);
}

public sealed class PublishCompanyHandler(IWebsiteCmsStore store) : IPublishCompany
{
    public Task<CmsResult<CmsDraftEnvelope>> ExecuteAsync(
        PublishCompanyCommand command,
        CancellationToken cancellationToken) =>
        store.PublishCompanyAsync(
            command.DraftRevisionId,
            command.ExpectedRowVersion,
            cancellationToken);
}
