namespace A.Square.InternalSystem.Application.Abstractions;

/// <summary>
/// Names of shared authorization policies that module APIs attach to their endpoints. The Host owns the policy
/// definitions; modules only reference the names.
/// </summary>
public static class InternalAuthorizationPolicies
{
    /// <summary>
    /// The caller carries a verified external identity, judged by the same <see cref="IExternalRequestIdentityAccessor"/>
    /// the module handlers use. Authorization beyond "authenticated" (active employee, role, department scope) stays
    /// in the module handlers.
    /// </summary>
    public const string AuthenticatedInternalUser = "Internal.AuthenticatedUser";
}
