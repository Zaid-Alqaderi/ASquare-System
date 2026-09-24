namespace A.Square.InternalSystem.Website.Cms.Application;

/// <summary>
/// Actor stamps for CMS publication events and audit rows.
/// Resolved today by a Dev placeholder; later replaced by the Express↔.NET CMS proof flow.
/// </summary>
public sealed record CmsPublicationActor(
    Guid ActorTenantId,
    Guid ActorObjectId,
    Guid CorrelationId);
