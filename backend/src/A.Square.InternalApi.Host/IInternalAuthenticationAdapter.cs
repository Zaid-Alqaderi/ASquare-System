namespace A.Square.InternalApi.Host;

/// <summary>
/// Marker implemented by the selected authentication provider integration.
/// The Host owns no provider claims, group identifiers, tenant identifiers, or secrets.
/// </summary>
public interface IInternalAuthenticationAdapter
{
    string ProviderName { get; }
}
