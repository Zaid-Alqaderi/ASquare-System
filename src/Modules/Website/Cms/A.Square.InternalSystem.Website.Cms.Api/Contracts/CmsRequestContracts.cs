namespace A.Square.InternalSystem.Website.Cms.Api.Contracts;

public sealed record CmsFieldUpdateRequest(
    string Field,
    string? Value,
    Guid DraftRevisionId,
    long ExpectedRowVersion);

public sealed record CmsPublishRequest(Guid DraftRevisionId, long ExpectedRowVersion);
