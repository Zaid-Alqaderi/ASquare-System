namespace A.Square.InternalSystem.Website.Cms.Application.Ports;

/// <summary>
/// Future authorization boundary for CMS publication actor identity.
/// P0 does not authenticate; a placeholder supplies Dev Guids until
/// CEO → A-System proof → Express → CMS JWT is implemented.
/// </summary>
public interface ICmsPublicationActorAccessor
{
    ValueTask<CmsPublicationActor> GetActorAsync(CancellationToken cancellationToken = default);
}
