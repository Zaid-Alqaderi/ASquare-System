using A.Square.InternalSystem.Website.Cms.Application.Contracts;
using A.Square.InternalSystem.Website.Cms.Application.Ports;

namespace A.Square.InternalSystem.Website.Cms.Application.Departments;

public sealed record UpdateDepartmentFieldCommand(
    string PublicRouteKey,
    string Field,
    string? Value,
    Guid DraftRevisionId,
    long ExpectedRowVersion);

public sealed record UpdateDepartmentFeatureFieldCommand(
    string PublicRouteKey,
    Guid FeatureId,
    string Field,
    string? Value,
    Guid DraftRevisionId,
    long ExpectedRowVersion);

public sealed record PublishDepartmentCommand(
    string PublicRouteKey,
    Guid DraftRevisionId,
    long ExpectedRowVersion);

public interface IGetOrCreateDepartmentDraft
{
    Task<CmsResult<CmsDepartmentDraftDto>> ExecuteAsync(string publicRouteKey, CancellationToken cancellationToken);
}

public interface IUpdateDepartmentField
{
    Task<CmsResult<CmsDepartmentDraftDto>> ExecuteAsync(
        UpdateDepartmentFieldCommand command,
        CancellationToken cancellationToken);
}

public interface IUpdateDepartmentFeatureField
{
    Task<CmsResult<CmsDepartmentDraftDto>> ExecuteAsync(
        UpdateDepartmentFeatureFieldCommand command,
        CancellationToken cancellationToken);
}

public interface IPublishDepartment
{
    Task<CmsResult<CmsDraftEnvelope>> ExecuteAsync(
        PublishDepartmentCommand command,
        CancellationToken cancellationToken);
}

public sealed class GetOrCreateDepartmentDraftHandler(IWebsiteCmsStore store) : IGetOrCreateDepartmentDraft
{
    public Task<CmsResult<CmsDepartmentDraftDto>> ExecuteAsync(
        string publicRouteKey,
        CancellationToken cancellationToken) =>
        store.GetOrCreateDepartmentDraftAsync(publicRouteKey, cancellationToken);
}

public sealed class UpdateDepartmentFieldHandler(IWebsiteCmsStore store) : IUpdateDepartmentField
{
    public Task<CmsResult<CmsDepartmentDraftDto>> ExecuteAsync(
        UpdateDepartmentFieldCommand command,
        CancellationToken cancellationToken) =>
        store.UpdateDepartmentFieldAsync(
            command.PublicRouteKey,
            command.Field,
            command.Value,
            command.DraftRevisionId,
            command.ExpectedRowVersion,
            cancellationToken);
}

public sealed class UpdateDepartmentFeatureFieldHandler(IWebsiteCmsStore store) : IUpdateDepartmentFeatureField
{
    public Task<CmsResult<CmsDepartmentDraftDto>> ExecuteAsync(
        UpdateDepartmentFeatureFieldCommand command,
        CancellationToken cancellationToken) =>
        store.UpdateDepartmentFeatureFieldAsync(
            command.PublicRouteKey,
            command.FeatureId,
            command.Field,
            command.Value,
            command.DraftRevisionId,
            command.ExpectedRowVersion,
            cancellationToken);
}

public sealed class PublishDepartmentHandler(IWebsiteCmsStore store) : IPublishDepartment
{
    public Task<CmsResult<CmsDraftEnvelope>> ExecuteAsync(
        PublishDepartmentCommand command,
        CancellationToken cancellationToken) =>
        store.PublishDepartmentAsync(
            command.PublicRouteKey,
            command.DraftRevisionId,
            command.ExpectedRowVersion,
            cancellationToken);
}
