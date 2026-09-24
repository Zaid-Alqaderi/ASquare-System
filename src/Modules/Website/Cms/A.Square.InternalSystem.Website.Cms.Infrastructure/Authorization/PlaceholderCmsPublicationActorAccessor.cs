using A.Square.InternalSystem.Website.Cms.Application;
using A.Square.InternalSystem.Website.Cms.Application.Ports;

namespace A.Square.InternalSystem.Website.Cms.Infrastructure.Authorization;

/// <summary>
/// Temporary Dev actor stamps for typed Human publication events and content authz audit.
/// Replace with Express↔.NET CMS proof validation before production use.
/// </summary>
public sealed class PlaceholderCmsPublicationActorAccessor : ICmsPublicationActorAccessor
{
    public static readonly Guid DevelopmentActorTenantId =
        Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    public static readonly Guid DevelopmentActorObjectId =
        Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    public ValueTask<CmsPublicationActor> GetActorAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(
            new CmsPublicationActor(
                DevelopmentActorTenantId,
                DevelopmentActorObjectId,
                Guid.NewGuid()));
}
