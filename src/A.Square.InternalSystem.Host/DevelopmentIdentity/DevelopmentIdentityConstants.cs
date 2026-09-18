namespace A.Square.InternalSystem.Host.DevelopmentIdentity;

internal static class DevelopmentIdentityConstants
{
    /// <summary>
    /// Synthetic provider marker for Development-only identities. Not a real IdP and never written
    /// to <c>employee_identity_links</c>.
    /// </summary>
    public const string Provider = "development-local";
}
