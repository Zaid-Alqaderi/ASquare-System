namespace A.Square.InternalSystem.Foundation.Domain;

/// <summary>
/// Stable identity material supplied by the authentication owner. It is not a local employee id.
/// </summary>
public sealed record ExternalIdentitySubject(
    string IdentityProvider,
    string? TenantId,
    string SubjectId);
